using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using System.Xml.Linq;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core;
using Oscova.Agents.Core.ApiContracts.Audit;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Secrets;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Core.Users;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Memory;
using Oscova.Agents.Secrets;
using Oscova.Agents.Utils;
using Oscova.Agents.Vector;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Memory;

/// <summary>Maintains one user's Knowledge collection and selects authorized passages for chat and preview.</summary>
public sealed class KnowledgeRecallService : IAsyncDisposable
{
    private readonly string _userId;
    private readonly string _userRoot;
    private readonly string _root;
    private readonly IEmbeddingGeneratorFactory _embeddings;
    private readonly ModelProviderSettings _providers;
    private readonly IVaultDataProtector _vault;
    private readonly PrivacySettings _privacy;
    private volatile bool _indexUnavailable;
    private readonly IUserFileBackupService _backups;
    private readonly IEgressAuditStore _egress;
    private readonly ILogger<KnowledgeRecallService> _logger;
    private readonly DurableVectorIndex _index;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Channel<byte> _requests = Channel.CreateBounded<byte>(1);
    private readonly Task _worker;
    private readonly Lock _sync = new();
    private Dictionary<string, Source> _ready = new();
    private sealed record Source(string Generation, string Entry);
    private sealed record Evidence(int Offset, string Excerpt);

    public KnowledgeRecallService(string userId, MemorySettings settings, ModelProviderSettings providers, PrivacySettings privacy,
        IEmbeddingGeneratorFactory embeddings, IUserDirectoryService directories, IVaultDataProtector vault,
        IUserFileBackupService backups, IEgressAuditStore egress, ILogger<KnowledgeRecallService> logger)
    {
        _userId = userId;
        _userRoot = directories.GetUserDirectoryPath(userId);
        _root = directories.GetWorkspaceDirectoryPath(userId, UserFileNames.KnowledgeWorkspaceDirectory);
        _embeddings = embeddings;
        _providers = providers;
        _privacy = privacy;
        _vault = vault;
        _backups = backups;
        _egress = egress;
        _logger = logger;
        Settings = settings;
        var memory = directories.GetMemoryDirectoryPath(userId);
        _index = EncryptedVectorStorage.CreateIndex(vault, userId, Path.Combine(memory, "vectors.db"),
            Path.Combine(memory, UserFileNames.KnowledgeIndexManifestFile), "knowledge", logger);
        _worker = ProcessRequestsAsync(_lifetime.Token);
    }

    public MemorySettings Settings { get; }
    public DurableVectorSpace? Space => EmbeddingGeneratorFactory.CreateVectorSpace(_providers.SelectedEmbeddingModelProvider);
    public double MinimumSimilarity => Settings.MinimumSimilarity(Space);

    public async Task UpdateSettingsAsync(bool enabled, double threshold)
    {
        var changed = enabled != Settings.Enabled;
        await Settings.UpdateAsync(enabled, Space, threshold).ConfigureAwait(false);
        if (changed) { Invalidate(); }
    }

    public async Task ReloadSettingsAsync()
    {
        await Settings.ReloadAsync().ConfigureAwait(false);
        Invalidate();
    }

    public string? SourceId(string path) => PathHelper.IsPathWithinDirectory(path, _root)
        ? PathHelper.ToWorkspaceAgentPath(UserFileNames.KnowledgeWorkspaceDirectory) + "/" +
            (PathHelper.ArePathsEqual(path, _root) ? string.Empty : PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(_root, path)))
        : null;

    // A committed change hides the old generation immediately. A capacity-one signal coalesces further writes.
    public void Invalidate(string? path = null)
    {
        if (path is not null && Path.GetFileName(path).Equals("index.md.enc", StringComparison.OrdinalIgnoreCase))
        {
            path = Path.GetDirectoryName(path);
        }

        var source = path is null ? null : SourceId(path);
        if (path is not null && (source is null || !Settings.Enabled)) { return; }

        lock (_sync)
        {
            _ready = source is null ? new() : _ready.Where(pair => pair.Key != source &&
                !pair.Key.StartsWith(source.TrimEnd('/') + "/", StringComparison.Ordinal)).ToDictionary();
            if (Settings.Enabled) { _requests.Writer.TryWrite(0); }
        }
    }

    private async Task ProcessRequestsAsync(CancellationToken ct)
    {
        await foreach (var _ in _requests.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            await ReconcileAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task ReconcileAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!Settings.Enabled || Space is not { } space || !_vault.IsAvailable(_userId)) { return; }

            var resolution = await _embeddings.CreateAsync(cancellationToken: ct).ConfigureAwait(false);
            using var generator = resolution.Generator;
            if (generator is null) { return; }

            Dictionary<string, Source> starting;
            lock (_sync) { starting = _ready; }

            var current = new Dictionary<string, Source>();
            var snapshot = await _index.GetSnapshotAsync(ct).ConfigureAwait(false);
            var reuse = snapshot.IsTrusted && snapshot.Fingerprint == space.Fingerprint && snapshot.VectorDimensions == space.VectorDimensions;

            if (!Directory.Exists(_root) || PathHelper.HasSymlinkInPath(_root, _userRoot)) { return; }

            if (!reuse) { await _index.ResetAsync(space, ct).ConfigureAwait(false); }

            foreach (var bundle in Directory.EnumerateFiles(_root, "index.md.enc",
                         new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            {
                var header = await EncryptedFileContent.ReadAllTextAsync(_userId, bundle, _vault, ct).ConfigureAwait(false);
                if (!PersonalKnowledgeFiles.HasBundleHeader(header)) { continue; }

                var store = new EncryptedKnowledgeStore(_userId, _userRoot, Path.GetDirectoryName(bundle)!,
                    UserFileLimits.MaxEditSizeBytes, _backups, _vault);
                await foreach (var concept in store.ReadIndexEntriesAsync(ct).ConfigureAwait(false))
                {
                    var id = SourceId(concept.Path)!;
                    var generation = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                        new[] { concept.Title, concept.Description, concept.Body })));
                    current[id] = new(generation, concept.Entry);
                    if (reuse && snapshot.Sources.TryGetValue(id, out var prior) &&
                        prior.State == DurableVectorSourceState.Committed && prior.GenerationId == generation) { continue; }

                    var passages = KnowledgePassages.Split(concept.Body).DefaultIfEmpty(new(0, string.Empty, string.Empty));
                    var chunks = new List<DurableVectorChunk>();
                    foreach (var batch in passages.Chunk(128))
                    {
                        // A scan keeps its budget admission. Revoked privacy, vault or provider access still stops the next send.
                        if (!Settings.Enabled || space != Space || !_vault.IsAvailable(_userId) ||
                            _privacy.IsLocalOnly && _embeddings.DescribeEgress() is { IsCloud: true }) { return; }

                        await AuditAsync(EgressAuditKinds.SourceEmbeddingIndexing, ct).ConfigureAwait(false);
                        var vectors = await generator.GenerateAsync(batch.Select(p => $"{concept.Title}\n{concept.Description}\n{p.Text}"),
                            cancellationToken: ct).ConfigureAwait(false);
                        for (var i = 0; i < batch.Length; i++)
                        {
                            chunks.Add(new(batch[i].Text.Length == 0 ? concept.Entry : batch[i].Text, vectors[i].Vector, chunks.Count,
                                JsonSerializer.Serialize(new Evidence(batch[i].Offset, batch[i].Excerpt))));
                        }
                    }

                    if (!Settings.Enabled || Space != space) { return; }

                    await _index.ReplaceAsync(space, id, generation, chunks, cancellationToken: ct).ConfigureAwait(false);
                }
            }

            if (!Settings.Enabled || Space != space) { return; }

            foreach (var id in snapshot.Sources.Keys.Except(current.Keys))
            {
                await _index.DeleteSourceAsync(id, space.VectorDimensions, ct).ConfigureAwait(false);
            }

            _indexUnavailable = false;
            // A write during this scan already queued another pass and removed its stale candidates.
            lock (_sync) { if (ReferenceEquals(starting, _ready) && space == Space) { _ready = current; } }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (LocalOnlyEmbeddingProviderBlockedException) { }
        catch (Exception ex)
        {
            _indexUnavailable = true;
            _logger.LogWarning(ex, "Knowledge indexing paused for user {UserId}.", _userId);
        }
        finally { _gate.Release(); }
    }

    public Task<KnowledgeSearchResult> GetStatusAsync(bool localOnly, CancellationToken ct) =>
        WithProviderAsync(localOnly, null, ct);

    public Task<KnowledgeSearchResult> SearchAsync(string query, bool memoryEnabled, bool localOnly,
        IReadOnlyList<AllowedDirectory> grants, IReadOnlySet<string> seen, Func<string, bool> isVisible,
        CancellationToken ct, string? threadId = null)
    {
        if (!Settings.Enabled || !memoryEnabled || string.IsNullOrWhiteSpace(query) ||
            !grants.Any(g => g.Kind == DirectorySourceKind.LocalPath &&
                g.Label.Equals(UserFileNames.KnowledgeWorkspaceDirectory, StringComparison.OrdinalIgnoreCase) &&
                PathHelper.ArePathsEqual(g.Value, _root))) { return Task.FromResult(KnowledgeSearchResult.Empty); }

        return WithProviderAsync(localOnly, async generator =>
        {
            var space = Space;
            lock (_sync) { if (_ready.Count == 0 || space is null) { return IndexStatus(); } }

            await AuditAsync(EgressAuditKinds.SourceEmbeddingSearch, ct, threadId).ConfigureAwait(false);
            var vector = await generator.GenerateAsync(query, cancellationToken: ct).ConfigureAwait(false);
            var selected = new Dictionary<string, KnowledgeMatch>(StringComparer.Ordinal);
            var hits = await _index.SearchAsync(space, vector, 2, ct, hit =>
            {
                lock (_sync)
                {
                    if (!_ready.TryGetValue(hit.SourceId, out var source) || source.Generation != hit.GenerationId ||
                        seen.Contains(hit.SourceId) || selected.ContainsKey(hit.SourceId)) { return false; }

                    var excerpt = JsonSerializer.Deserialize<Evidence>(hit.Metadata!)!.Excerpt;
                    if (isVisible(excerpt.Length > 0 ? excerpt : source.Entry)) { return false; }

                    selected.Add(hit.SourceId, new(hit.SourceId, source.Entry, excerpt, 1 - hit.Score!.Value));
                    return true;
                }
            }).ConfigureAwait(false);

            lock (_sync)
            {
                if (!Settings.Enabled || Space != space) { return KnowledgeSearchResult.Empty; }

                return new(hits.Where(hit => _ready.TryGetValue(hit.SourceId, out var s) && s.Generation == hit.GenerationId)
                    .Select(hit => selected[hit.SourceId]).ToArray());
            }
        }, ct);
    }

    private KnowledgeSearchResult IndexStatus() =>
        _indexUnavailable ? new([], KnowledgeRecallStatus.Connection) : KnowledgeSearchResult.Empty;

    private async Task<KnowledgeSearchResult> WithProviderAsync(bool localOnly,
        Func<IEmbeddingGenerator<string, Embedding<float>>, Task<KnowledgeSearchResult>>? search, CancellationToken ct)
    {
        if (!_vault.IsAvailable(_userId)) { return new([], KnowledgeRecallStatus.Locked); }

        try
        {
            var resolution = await _embeddings.CreateAsync(localOnly, ct).ConfigureAwait(false);
            using var generator = resolution.Generator;
            if (generator is null)
            {
                return new([], resolution.UnavailableReason is null ? KnowledgeRecallStatus.NoProvider : KnowledgeRecallStatus.Budget);
            }

            return search is null ? IndexStatus() : await search(generator).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (LocalOnlyEmbeddingProviderBlockedException) { return new([], KnowledgeRecallStatus.LocalOnly); }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Knowledge recall unavailable for user {UserId}.", _userId);
            return new([], KnowledgeRecallStatus.Connection);
        }
    }

    private Task AuditAsync(string source, CancellationToken ct, string? threadId = null) => _embeddings.DescribeEgress() is { IsCloud: true } info
        ? _egress.AppendAsync(_userId, new EgressAuditRecord
        {
            Kind = EgressAuditKinds.Embedding,
            Source = source,
            ThreadId = threadId,
            ProviderId = info.ProviderId,
            ModelId = info.ModelId
        }, ct) : Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        _requests.Writer.TryComplete();
        await _lifetime.CancelAsync().ConfigureAwait(false);
        try { await _worker.ConfigureAwait(false); }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }

        _lifetime.Dispose();
        _gate.Dispose();
        _index.Dispose();
    }
}

public enum KnowledgeRecallStatus { Ready, Locked, NoProvider, LocalOnly, Budget, Connection }

public sealed record KnowledgeSearchResult(IReadOnlyList<KnowledgeMatch> Matches, KnowledgeRecallStatus Status = KnowledgeRecallStatus.Ready)
{
    public static KnowledgeSearchResult Empty { get; } = new([]);

    public IReadOnlyList<KnowledgeMatch> Included(double minimum) =>
        Matches.Where(match => match.Similarity >= minimum).ToArray();
}

public sealed record KnowledgeMatch(string Source, string Entry, string Excerpt, double Similarity)
{
    public string Render() => new XElement("retrieved_knowledge", new XAttribute("source", Source), "\n",
        new XElement("index_entry", Entry), "\n",
        Excerpt.Length == 0 ? null : new XElement("excerpt", Excerpt), Excerpt.Length == 0 ? null : "\n")
        .ToString(SaveOptions.DisableFormatting);
}

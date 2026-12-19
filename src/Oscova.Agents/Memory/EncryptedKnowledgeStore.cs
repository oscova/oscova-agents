using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Persistence;
using Oscova.Agents.Search;
using Oscova.Agents.Secrets;
using Oscova.Agents.Utils;
using YamlDotNet.Core;

namespace Oscova.Agents.Memory;

/// <summary>Shares encrypted concept persistence, discovery and derived indexes across caller-owned knowledge bundles.</summary>
public sealed class EncryptedKnowledgeStore
{
    /// <summary>Appended when a deletion updated its live indexes but could not preserve their history.</summary>
    public const string IndexHistoryWarning = "\nIndex history could not be updated.";

    private const string FileSuffix = ".md" + EncryptedFileContent.FileExtension;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> MutationGates = new(StringComparer.Ordinal);
    // An escaped closing bracket belongs to the label so generated links retain their document target.
    private static readonly Regex MarkdownLinks = new(@"\[(?:\\\]|[^\]])*\]\((?:<(?<target>[^>]+)>|(?<target>[^)\s]+))(?:\s+""[^""]*"")?\)",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private readonly string _userId;
    private readonly string _userRoot;
    private readonly string _root;
    private readonly string _keyOwner;
    private readonly string _purpose;
    private readonly long _maxTextSizeBytes;
    private readonly IUserFileBackupService _fileBackups;
    private readonly IContentProtector _protector;
    private readonly YamlConverter _yaml = new();

    /// <summary>Binds a bundle folder to its encryption key, keeping file history for documents inside the user's directory.</summary>
    /// <param name="userId">The user whose writes are serialized and whose file history keeps earlier versions.</param>
    /// <param name="userRoot">The user's directory.</param>
    /// <param name="root">The bundle folder: a path relative to <paramref name="userRoot"/>, or an already authorized absolute path.</param>
    /// <param name="maxTextSizeBytes">The largest document or index in UTF-8 bytes.</param>
    /// <param name="fileBackups">Keeps the version before each change.</param>
    /// <param name="protector">Encrypts and decrypts documents.</param>
    /// <param name="keyOwner">The vault key owner for this folder. Defaults to <paramref name="userId"/>.</param>
    /// <param name="purpose">The protection purpose for this folder.</param>
    public EncryptedKnowledgeStore(string userId, string userRoot, string root, long maxTextSizeBytes,
        IUserFileBackupService fileBackups, IContentProtector protector, string? keyOwner = null,
        string purpose = EncryptedFileContent.ProtectionPurpose)
    {
        _userId = userId;
        _userRoot = Path.GetFullPath(userRoot);
        if (!Path.IsPathFullyQualified(root) &&
            !PathHelper.TryResolveContainedPath(_userRoot, PathHelper.ToPlatformRelativePath(root), out root))
        {
            throw new UnauthorizedAccessException("Knowledge root is outside the user's directory or contains a linked path.");
        }

        _root = Path.GetFullPath(root);
        _maxTextSizeBytes = maxTextSizeBytes;
        _fileBackups = fileBackups;
        _protector = protector;
        _keyOwner = keyOwner ?? userId;
        _purpose = purpose;
    }

    /// <summary>Reports a committed change at its host path after the documents and indexes have been written.</summary>
    public Action<string>? Changed { private get; init; }

    /// <summary>Reports only a successful full concept read, excluding indexes and reserved logs.</summary>
    public Action<string>? ConceptRead { private get; init; }

    /// <summary>Returns the canonical ID for a new or existing contained concept.</summary>
    public string ResolveConceptId(string conceptId)
    {
        if (string.IsNullOrWhiteSpace(conceptId) || Path.IsPathRooted(conceptId) ||
            Uri.TryCreate(conceptId, UriKind.Absolute, out _) || conceptId.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            throw new AgentMemoryValidationException("conceptId must be a nonempty bundle-relative path without .md.");
        }

        var id = ResolveReference(conceptId);
        if (IsReserved(id))
        {
            throw new AgentMemoryValidationException("conceptId cannot name index or log at any directory level.");
        }

        return id;
    }

    /// <summary>Reads one concept or directory index, deriving absent indexes from actual saved documents.</summary>
    public async Task<string?> ReadAsync(string? document = null, CancellationToken ct = default)
    {
        var id = string.IsNullOrWhiteSpace(document) ? "index" : ResolveReference(document);
        var text = await ReadTextAsync(id, ct).ConfigureAwait(false);
        if (Path.GetFileName(id).Equals("index", StringComparison.OrdinalIgnoreCase))
        {
            return text ?? await BuildIndexAsync(ParentDirectory(id), new Dictionary<string, string>(), ct).ConfigureAwait(false);
        }

        if (text is null) { return null; }

        if (IsReserved(id)) { return text; }

        var concept = ParseConcept(id, text);
        var links = GetLinks(concept).ToArray();
        var result = $"conceptId: {id}\ndocument: {LinkPath(id)}\n\n{text}";
        if (links.Length > 0)
        {
            result += "\n\nLinked documents:\n" + string.Join("\n", links.Select(link =>
                $"- {LinkPath(link)}" + (File.Exists(ResolveFile(link)) ? string.Empty : " (not saved)")));
        }

        ConceptRead?.Invoke(ResolveFile(id));
        return result;
    }

    /// <summary>Finds documents whose frontmatter matches <paramref name="where"/>, best query match first, otherwise in ID order.</summary>
    public async Task<IReadOnlyList<(string Id, IReadOnlyDictionary<string, object?> Frontmatter)>> FindAsync(
        string? query, IReadOnlyDictionary<string, object?>? where = null, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(query) && LexicalSearchStrategy.FindTokenMatches(query, query).Count == 0)
        {
            throw new AgentMemoryValidationException("query must contain a word with at least two letters or digits.");
        }

        var filter = where is { Count: > 0 } ? ToMetadata(where, "where") : null;
        var concepts = new List<Concept>();
        foreach (var id in EnumerateConceptIds().Order(StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var concept = ParseConcept(id, (await ReadTextAsync(id, ct).ConfigureAwait(false))!);
            if (filter is null || filter.All(field => concept.Metadata.TryGetValue(field.Key, out var value) && MatchesValue(value, field.Value)))
            {
                concepts.Add(concept);
            }
        }

        if (string.IsNullOrWhiteSpace(query)) { return concepts.Select(concept => (concept.Id, (IReadOnlyDictionary<string, object?>)concept.Metadata)).ToArray(); }

        var documents = concepts.Select(concept => new LexicalSearchDocument(concept.Id,
            DisplayTitle(concept), $"{MetadataText(concept, "description")}\n{concept.Body}",
            concept.Metadata.TryGetValue("tags", out var tags) && tags is IEnumerable<object> values
                ? values.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty).ToArray() : [])).ToArray();
        var byId = concepts.ToDictionary(concept => concept.Id, StringComparer.Ordinal);
        return LexicalSearchStrategy.Search(query, documents, documents.Length)
            .Select(id => (id, (IReadOnlyDictionary<string, object?>)byId[id].Metadata)).ToArray();
    }

    /// <summary>Creates or updates one concept while preserving metadata not supplied by the writer.</summary>
    public Task<string> SaveAsync(string conceptId, IReadOnlyDictionary<string, object?> frontmatter, string content,
        CancellationToken ct = default) => MutateAsync(async () =>
    {
        var id = ResolveConceptId(conceptId);
        var existing = await ReadTextAsync(id, CancellationToken.None).ConfigureAwait(false);
        var fields = existing is null ? new Dictionary<string, object?>() : ParseConcept(id, existing).Metadata;
        ApplyMetadata(fields, frontmatter);
        return await CommitConceptAsync(id, fields, content, existing).ConfigureAwait(false);
    }, ct);

    /// <summary>Reads one saved concept's parsed metadata and body, or null when it is absent.</summary>
    public async Task<(IReadOnlyDictionary<string, object?> Metadata, string Body)?> ReadConceptAsync(string conceptId,
        CancellationToken ct = default)
    {
        var id = ResolveConceptId(conceptId);
        var text = await ReadTextAsync(id, ct).ConfigureAwait(false);
        if (text is null) { return null; }

        var concept = ParseConcept(id, text);
        return (concept.Metadata, concept.Body);
    }

    /// <summary>Changes the given frontmatter fields of an existing concept, keeping its body and never creating it.</summary>
    public Task<string> UpdateAsync(string conceptId, IReadOnlyDictionary<string, object?> frontmatter,
        CancellationToken ct = default) => MutateAsync(async () =>
    {
        var id = ResolveConceptId(conceptId);
        var existing = await ReadTextAsync(id, CancellationToken.None).ConfigureAwait(false)
            ?? throw new AgentMemoryValidationException($"{id} does not exist, so nothing was saved. Supply content to create it.");
        var concept = ParseConcept(id, existing);
        ApplyMetadata(concept.Metadata, frontmatter);
        return await CommitConceptAsync(id, concept.Metadata, concept.Body, existing).ConfigureAwait(false);
    }, ct);

    /// <summary>Appends body text to a concept, applying the given frontmatter and keeping its complete body.</summary>
    public Task<string> AppendAsync(string conceptId, IReadOnlyDictionary<string, object?> frontmatter, string content,
        CancellationToken ct = default) => MutateAsync(async () =>
    {
        var id = ResolveConceptId(conceptId);
        var existing = await ReadTextAsync(id, CancellationToken.None).ConfigureAwait(false);
        var concept = existing is null ? null : ParseConcept(id, existing);
        var fields = concept?.Metadata ?? new Dictionary<string, object?>();
        ApplyMetadata(fields, frontmatter);
        // Appended text starts on its own line.
        var body = concept?.Body ?? string.Empty;
        if (body.Length > 0 && !body.EndsWith('\n') && !content.StartsWith('\n')) { body += "\n"; }

        return await CommitConceptAsync(id, fields, body + content, existing).ConfigureAwait(false);
    }, ct);

    /// <summary>Deletes one concept, maintains its indexes and reports surviving links without cascading deletion.</summary>
    public Task<string> DeleteAsync(string conceptId, CancellationToken ct = default) => MutateAsync(async () =>
    {
        var id = ResolveConceptId(conceptId);
        if (!File.Exists(ResolveFile(id))) { return $"Concept not found: {id}."; }

        var references = new List<string>();
        foreach (var otherId in EnumerateConceptIds().Where(candidate => !PathHelper.ArePathsEqual(ResolveFile(candidate), ResolveFile(id))))
        {
            var concept = ParseConcept(otherId, (await ReadTextAsync(otherId, CancellationToken.None).ConfigureAwait(false))!);
            if (GetLinks(concept).Any(link => PathHelper.ArePathsEqual(ResolveFile(link), ResolveFile(id)))) { references.Add(otherId); }
        }

        File.Delete(ResolveFile(id));
        var archived = await RebuildIndexesCoreAsync(id, new Dictionary<string, string>(), reconcile: true).ConfigureAwait(false);
        Changed?.Invoke(ResolveFile(id));
        return $"Deleted concept: {id}.\n" + (references.Count == 0
            ? "No remaining inbound links." : "Remaining inbound links: " + string.Join(", ", references)) + (archived ? "" : IndexHistoryWarning);
    }, ct);

    /// <summary>Deletes every concept outside an excluded directory and rebuilds the entry index once.</summary>
    /// <param name="excludedDirectory">Directory kept untouched, such as daily memory, or null for the whole store.</param>
    /// <param name="snapshot">Replaces the sibling <c>.bak</c> folder with the store's files before deleting.</param>
    /// <param name="ct">Cancels the wait for the store gate.</param>
    public Task<string> DeleteAllAsync(string? excludedDirectory, bool snapshot, CancellationToken ct = default) => MutateAsync(async () =>
    {
        // Only files the store owns are copied or deleted. Foreign files such as the conversation vector database stay.
        var ids = EnumerateConceptIds(includeReserved: true).Where(id => !IsExcluded(id, excludedDirectory)).ToArray();
        if (snapshot)
        {
            // The sibling snapshot is a support-only safety net for this bulk delete, so it holds one copy and no versions.
            if (!PathHelper.TryResolveContainedPath(_userRoot, Path.GetRelativePath(_userRoot, _root) + ".bak", out var target))
            {
                throw new UnauthorizedAccessException("Knowledge snapshot is outside the user's directory or contains a linked path.");
            }

            if (Directory.Exists(target)) { Directory.Delete(target, recursive: true); }

            foreach (var id in ids)
            {
                var destination = Path.Combine(target, Path.GetRelativePath(_root, ResolveFile(id)));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(ResolveFile(id), destination);
            }
        }

        // The root index is rewritten below, so only concepts and subdirectory indexes are removed.
        var removed = ids.Where(id => ParentDirectory(id).Length > 0 || !IsReserved(id)).ToArray();
        foreach (var id in removed)
        {
            File.Delete(ResolveFile(id));
        }

        foreach (var directory in removed.SelectMany(Ancestors).Distinct(StringComparer.Ordinal).OrderByDescending(directory => directory.Length))
        {
            var path = ResolveDirectory(directory);
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) { Directory.Delete(path); }
        }

        var archived = await RebuildIndexesCoreAsync("index", new Dictionary<string, string>(), reconcile: true).ConfigureAwait(false);
        Changed?.Invoke(_root);
        return $"Deleted {ids.Count(id => !IsReserved(id))} concepts." + (archived ? "" : IndexHistoryWarning);
    }, ct);

    /// <summary>Validates a complete user-edited concept before committing its encrypted file and indexes.</summary>
    public Task<string> EditDocumentAsync(string document, string content, CancellationToken ct = default) => MutateAsync(async () =>
    {
        var id = ResolveReference(document);
        if (IsReserved(id))
        {
            throw new AgentMemoryValidationException("Derived index and log files cannot be edited. Edit a concept document instead.");
        }

        var concept = ParseConcept(id, content);
        return await CommitConceptAsync(id, concept.Metadata, concept.Body, await ReadTextAsync(id, CancellationToken.None).ConfigureAwait(false)).ConfigureAwait(false);
    }, ct);

    /// <summary>Reconciles derived indexes after an authorized edit through another existing file surface.</summary>
    public Task RebuildIndexesAsync(string document, CancellationToken ct = default) => MutateAsync(async () =>
    {
        var id = ResolveReference(document);
        if (!IsReserved(id) && await ReadTextAsync(id, CancellationToken.None).ConfigureAwait(false) is { } text)
        {
            _ = ParseConcept(id, text);
        }

        await RebuildIndexesCoreAsync(id, new Dictionary<string, string>()).ConfigureAwait(false);
        return "Indexes reconciled.";
    }, ct);

    /// <summary>Reads the concepts reachable through the bundle's saved directory indexes.</summary>
    public async IAsyncEnumerable<(string Path, string Title, string Description, string Entry, string Body)> ReadIndexEntriesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var indexes = new Stack<string>();
        indexes.Push("index");
        var visited = new HashSet<string>(StringComparer.Ordinal);

        while (indexes.TryPop(out var indexId))
        {
            if (!visited.Add(indexId)) { continue; }

            var index = await ReadTextAsync(indexId, ct).ConfigureAwait(false);
            if (index is null) { continue; }

            foreach (var line in index.Split('\n', StringSplitOptions.TrimEntries))
            {
                if (!line.StartsWith("- [", StringComparison.Ordinal)) { continue; }

                var link = MarkdownLinks.Match(line);
                if (!link.Success || !link.Groups["target"].Value.StartsWith('/')) { continue; }

                var id = ResolveReference(link.Groups["target"].Value);
                if (Path.GetFileName(id) == "index") { indexes.Push(id); continue; }

                if (IsReserved(id) || !visited.Add(id)) { continue; }

                if (await ReadTextAsync(id, ct).ConfigureAwait(false) is { } text)
                {
                    var concept = ParseConcept(id, text);
                    yield return (ResolveFile(id), DisplayTitle(concept), MetadataText(concept, "description"), line, concept.Body);
                }
            }
        }
    }

    /// <summary>Lists actual concept IDs under an authorized directory.</summary>
    public IReadOnlyList<string> ListConceptIds(string directory) =>
        EnumerateConceptIds().Where(id => PathHelper.IsPathWithinDirectory(ResolveFile(id), ResolveDirectory(directory))).ToArray();

    private async Task<string> CommitConceptAsync(string id, Dictionary<string, object?> fields, string body, string? existing)
    {
        RequireType(fields);
        var result = $"{(existing is null ? "Created" : "Updated")} conceptId: {id}\ndocument: {LinkPath(id)}";

        // Keep generated.at and ciphertext stable when the caller did not change the concept.
        if (existing is not null)
        {
            var prior = ParseConcept(id, existing);
            prior.Metadata.Remove("generated");
            fields.Remove("generated");
            if (body == prior.Body && _yaml.Serialize(fields) == _yaml.Serialize(prior.Metadata)) { return result; }
        }

        var assembly = typeof(EncryptedKnowledgeStore).Assembly.GetName();
        fields["generated"] = new Dictionary<string, object?>
        {
            ["by"] = $"{assembly.Name}/{assembly.Version}",
            ["at"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
        };
        var text = MarkdownFrontmatter.Combine(_yaml.Serialize(fields), body);
        ValidateSize(text, "content");
        var archived = await RebuildIndexesCoreAsync(id, new Dictionary<string, string> { [id] = text }).ConfigureAwait(false);
        Changed?.Invoke(ResolveFile(id));
        return archived ? result : result + "\nSaved, but file history could not be updated.";
    }

    private static bool MatchesValue(object? value, object? expected)
    {
        // Compare collection contents so a filter selects only documents with the requested values.
        if (value is ICollection || expected is ICollection)
        {
            return JsonElement.DeepEquals(JsonSerializer.SerializeToElement(value), JsonSerializer.SerializeToElement(expected));
        }

        return string.Equals(Convert.ToString(value, CultureInfo.InvariantCulture), Convert.ToString(expected, CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private void ApplyMetadata(Dictionary<string, object?> fields, IReadOnlyDictionary<string, object?> supplied)
    {
        if (supplied.ContainsKey("generated") || supplied.ContainsKey("verified"))
        {
            throw new AgentMemoryValidationException("frontmatter.generated and frontmatter.verified cannot be supplied by the agent.");
        }

        foreach (var field in ToMetadata(supplied, "frontmatter")) { fields[field.Key] = field.Value; }
    }

    // JSON values from function arguments become the YAML scalars and collections saved documents hold.
    private IReadOnlyDictionary<string, object?> ToMetadata(IReadOnlyDictionary<string, object?> supplied, string field)
    {
        try { return _yaml.DeserializeMapping(JsonSerializer.Serialize(supplied)); }
        catch (Exception ex) when (ex is YamlException or InvalidDataException or JsonException)
        {
            throw new AgentMemoryValidationException($"{field} must be a metadata object with serializable values.");
        }
    }

    private async Task<bool> RebuildIndexesCoreAsync(string changedId, Dictionary<string, string> pending, bool reconcile = false)
    {
        var directory = ParentDirectory(changedId);
        while (true)
        {
            var indexId = directory.Length == 0 ? "index" : directory + "/index";
            pending[indexId] = await BuildIndexAsync(directory, pending, CancellationToken.None).ConfigureAwait(false);
            if (directory.Length == 0) { break; }

            directory = ParentDirectory(directory);
        }
        // Check every resulting file before any admitted save changes its concept or index.
        foreach (var file in pending) { ValidateSize(file.Value, file.Key + ".md"); }

        var tracked = new List<(string Path, string Content, Func<Task> Write)>();
        foreach (var file in pending)
        {
            if (await ReadTextAsync(file.Key, CancellationToken.None).ConfigureAwait(false) == file.Value) { continue; }

            var path = ResolveFile(file.Key);
            var stored = _protector.Protect(_keyOwner, _purpose, file.Value);
            Task Commit() => FileUtil.WriteAllTextAtomicAsync(path, stored);
            if (PathHelper.IsPathWithinDirectory(path, _userRoot))
            {
                var relative = PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(_userRoot, path));
                tracked.Add((relative, stored, Commit));
            }
            else { await Commit().ConfigureAwait(false); }
        }

        return tracked.Count == 0 || await VersionedFileWrite.SaveBatchAsync(_fileBackups, _userId, tracked, CancellationToken.None, reconcile).ConfigureAwait(false);
    }

    private async Task<string> BuildIndexAsync(string directory, IReadOnlyDictionary<string, string> pending, CancellationToken ct)
    {
        var path = ResolveDirectory(directory);
        var files = Directory.Exists(path)
            ? Directory.EnumerateFiles(path, "*" + FileSuffix).Select(FileId).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in pending.Keys.Where(id => PathHelper.ArePathsEqual(ResolveDirectory(ParentDirectory(id)), path)))
        {
            // Staged paths replace native file aliases so their current metadata has one index entry.
            files.RemoveWhere(existing => PathHelper.ArePathsEqual(ResolveFile(existing), ResolveFile(id)));
            files.Add(id);
        }

        var directories = Directory.Exists(path)
            ? Directory.EnumerateDirectories(path).Select(child => Path.GetRelativePath(_root, child).Replace('\\', '/')).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in pending.Keys)
        {
            var relative = directory.Length == 0 ? id : id.StartsWith(directory + "/", StringComparison.Ordinal) ? id[(directory.Length + 1)..] : string.Empty;
            var separator = relative.IndexOf('/');
            if (separator >= 0)
            {
                var child = (directory.Length == 0 ? string.Empty : directory + "/") + relative[..separator];
                if (!directories.Any(existing => PathHelper.ArePathsEqual(ResolveDirectory(existing), ResolveDirectory(child))))
                {
                    directories.Add(child);
                }
            }
        }

        var index = new StringBuilder();
        if (directory.Length == 0) { index.AppendLine("---\nokf_version: \"0.2\"\n---"); }

        index.AppendLine().AppendLine("# " + (directory.Length == 0 ? Path.GetFileName(_root) : Path.GetFileName(directory)));
        if (directories.Count > 0)
        {
            index.AppendLine().AppendLine("## Directories");
            foreach (var child in directories.Order(StringComparer.Ordinal))
            {
                _ = ResolveDirectory(child);
                index.AppendLine($"- [{InlineText(Path.GetFileName(child))}]({LinkPath(child + "/index")})");
            }
        }

        var concepts = files.Where(id => !IsReserved(id)).Order(StringComparer.Ordinal).ToArray();
        if (concepts.Length > 0) { index.AppendLine().AppendLine("## Concepts"); }

        foreach (var id in concepts)
        {
            var text = pending.TryGetValue(id, out var staged) ? staged : await ReadTextAsync(id, ct).ConfigureAwait(false);
            var concept = ParseConcept(id, text!);
            var description = MetadataText(concept, "description");
            index.AppendLine($"- [{InlineText(DisplayTitle(concept))}]({LinkPath(id)})" +
                (description.Length == 0 ? string.Empty : ": " + InlineText(description)));
        }

        if (directories.Count == 0 && concepts.Length == 0) { index.AppendLine().AppendLine("No saved concepts."); }

        return index.ToString();
    }

    private IEnumerable<string> EnumerateConceptIds(string directory = "", bool includeReserved = false)
    {
        var path = ResolveDirectory(directory);
        if (!Directory.Exists(path)) { yield break; }

        foreach (var file in Directory.EnumerateFiles(path, "*" + FileSuffix))
        {
            var id = FileId(file);
            _ = ResolveFile(id);
            if (includeReserved || !IsReserved(id)) { yield return id; }
        }

        foreach (var child in Directory.EnumerateDirectories(path))
        {
            var relative = Path.GetRelativePath(_root, child).Replace('\\', '/');
            foreach (var id in EnumerateConceptIds(relative, includeReserved)) { yield return id; }
        }
    }

    private bool IsExcluded(string id, string? excludedDirectory) => excludedDirectory is not null &&
        (PathHelper.ArePathsEqual(ResolveFile(id), ResolveFile(excludedDirectory)) ||
         PathHelper.IsPathWithinDirectory(ResolveFile(id), ResolveDirectory(excludedDirectory)));

    private static IEnumerable<string> Ancestors(string id)
    {
        for (var directory = ParentDirectory(id); directory.Length > 0; directory = ParentDirectory(directory)) { yield return directory; }
    }

    private Concept ParseConcept(string id, string text)
    {
        try
        {
            var (yaml, body) = MarkdownFrontmatter.Split(text);
            if (string.IsNullOrWhiteSpace(yaml)) { throw new InvalidDataException(); }

            var fields = new Dictionary<string, object?>(_yaml.DeserializeMapping(yaml));
            RequireType(fields);
            return new Concept(id, fields, body);
        }
        catch (Exception ex) when (ex is InvalidDataException or YamlException or AgentMemoryValidationException)
        {
            // Parser exceptions can contain document text, so expose only the affected field and reference.
            throw new AgentMemoryValidationException($"frontmatter in {id}.md must be a YAML mapping with a nonempty string type.");
        }
    }

    private static void RequireType(IReadOnlyDictionary<string, object?> fields)
    {
        if (!fields.TryGetValue("type", out var type) || type is not string text || string.IsNullOrWhiteSpace(text))
        {
            throw new AgentMemoryValidationException("frontmatter.type must be a nonempty string.");
        }
    }

    private IEnumerable<string> GetLinks(Concept concept)
    {
        foreach (Match match in MarkdownLinks.Matches(concept.Body))
        {
            var target = match.Groups["target"].Value.Split('#', 2)[0];
            if (!target.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
                !target.StartsWith('/') && Uri.TryCreate(target, UriKind.Absolute, out _))
            {
                continue;
            }

            var relative = target.StartsWith('/') ? target.TrimStart('/') : ParentDirectory(concept.Id) + "/" + target;
            if (ParentDirectory(concept.Id).Length == 0 && !target.StartsWith('/')) { relative = target; }

            string id;
            try { id = ResolveReference(Uri.UnescapeDataString(relative)); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or AgentMemoryValidationException)
            {
                // A saved link never grants access beyond this bundle.
                continue;
            }

            yield return id;
        }
    }

    private async Task<string?> ReadTextAsync(string id, CancellationToken ct)
    {
        var text = await EncryptedFileContent.ReadAllTextAsync(_keyOwner, ResolveFile(id), _protector, ct, _purpose).ConfigureAwait(false);
        if (text is not null) { ValidateSize(text, id + ".md"); }

        return text;
    }

    private string ResolveReference(string reference)
    {
        var value = reference.Trim().Replace('\\', '/');
        // Rooted Markdown links use URI escaping, while bare concept IDs retain their literal characters.
        if (value.StartsWith('/')) { value = Uri.UnescapeDataString(value).TrimStart('/'); }

        if (value.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) { value = value[..^3]; }

        if (value.Length == 0 || Path.IsPathRooted(value) || Uri.TryCreate(value, UriKind.Absolute, out _))
        {
            throw new AgentMemoryValidationException("document must be a bundle-relative ID or Markdown path.");
        }

        return FileId(ResolveFile(value));
    }

    private string ResolveFile(string id) => ResolveDirectory(id + FileSuffix);

    private string ResolveDirectory(string relative)
    {
        if (!PathHelper.TryResolveContainedPath(_root, PathHelper.ToPlatformRelativePath(relative), out var path))
        {
            throw new UnauthorizedAccessException("Knowledge path escapes the authorized bundle or contains a linked path.");
        }

        return path;
    }

    private string FileId(string path) => Path.GetRelativePath(_root, path).Replace('\\', '/')[..^FileSuffix.Length];
    private static bool IsReserved(string id) =>
        Path.GetFileName(id).Equals("index", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(id).Equals("log", StringComparison.OrdinalIgnoreCase);
    private static string ParentDirectory(string id) => Path.GetDirectoryName(id)?.Replace('\\', '/') ?? string.Empty;
    private static string LinkPath(string id) => "/" + string.Join("/", (id + ".md").Split('/').Select(Uri.EscapeDataString));
    private static string InlineText(string value) => value.Replace('\r', ' ').Replace('\n', ' ').Replace("[", "\\[").Replace("]", "\\]");
    private static string MetadataText(Concept concept, string key) =>
        concept.Metadata.TryGetValue(key, out var value) && value is string text ? text : string.Empty;
    private static string DisplayTitle(Concept concept) =>
        MetadataText(concept, "title") is { Length: > 0 } title ? title : Path.GetFileName(concept.Id);

    private void ValidateSize(string text, string field)
    {
        if (Encoding.UTF8.GetByteCount(text) > _maxTextSizeBytes)
        {
            throw new AgentMemoryValidationException($"{field} exceeds {_maxTextSizeBytes} UTF-8 bytes. Shorten the complete document.");
        }
    }

    private async Task<string> MutateAsync(Func<Task<string>> mutation, CancellationToken ct)
    {
        var gate = MutationGates.GetOrAdd(_userId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try { return await mutation().ConfigureAwait(false); }
        finally { gate.Release(); }
    }

    /// <summary>Keeps a parsed concept's metadata and body together while its index is derived.</summary>
    private sealed record Concept(string Id, Dictionary<string, object?> Metadata, string Body);
}

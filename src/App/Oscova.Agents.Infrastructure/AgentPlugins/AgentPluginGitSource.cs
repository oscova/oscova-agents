using System.Text.Json.Nodes;
using LibGit2Sharp;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.AgentPlugins;

/// <summary>A fetched HTTPS Git repository that stages package trees straight from Git objects, running no hooks, checkouts or submodules.</summary>
internal sealed class AgentPluginGitSource(string origin, string directory, Repository repository, string? defaultBranch) : IDisposable
{
    /// <summary>Normalizes a GitHub HTTPS URL to its canonical origin, or returns null for anything else.</summary>
    public static string? Canonicalize(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(uri.Query))
        {
            return null;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length != 2 || !segments.All(PathHelper.IsSafePathSegment)) { return null; }

        var repo = segments[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? segments[1][..^4] : segments[1];
        return $"https://github.com/{segments[0].ToLowerInvariant()}/{repo.ToLowerInvariant()}";
    }

    /// <summary>Fetches branches and tags of an origin into a private temporary repository.</summary>
    public static Task<AgentPluginGitSource> OpenAsync(string origin, CancellationToken ct) => Task.Run(() =>
    {
        // Keep Git's branch paths short on Windows, even for deeply nested account folders.
        var directory = Directory.CreateTempSubdirectory().FullName;
        Repository.Init(directory, isBare: true);
        var repository = new Repository(directory);

        try
        {
            var url = origin + ".git";
            string[] refSpecs = ["+refs/heads/*:refs/remotes/origin/*", "+refs/tags/*:refs/tags/*"];
            repository.Network.Remotes.Add("origin", url, refSpecs[0]);

            Commands.Fetch(repository, "origin", refSpecs, new FetchOptions
            {
                OnTransferProgress = _ => !ct.IsCancellationRequested,
                TagFetchMode = TagFetchMode.None
            }, null);
            ct.ThrowIfCancellationRequested();
            var head = repository.Network.ListReferences(repository.Network.Remotes["origin"])
                .FirstOrDefault(reference => reference.CanonicalName == "HEAD")?.TargetIdentifier;
            return new AgentPluginGitSource(origin, directory, repository,
                head?.StartsWith("refs/heads/", StringComparison.Ordinal) == true ? head["refs/heads/".Length..] : null);
        }
        catch
        {
            repository.Dispose();
            TryDelete(directory);
            throw;
        }
    }, ct);

    /// <summary>Resolves a pinned commit first, then a branch or tag, then the remote's default branch.</summary>
    public Commit Resolve(string? reference, string? pin)
    {
        if (!string.IsNullOrWhiteSpace(pin))
        {
            return repository.Lookup<Commit>(pin) ?? throw new InvalidOperationException($"Revision {pin} was not found in {origin}.");
        }

        var name = string.IsNullOrWhiteSpace(reference) ? defaultBranch : reference;
        var commit = name is null ? null
            : repository.Branches[$"refs/remotes/origin/{name}"]?.Tip ?? (repository.Tags[name]?.PeeledTarget as Commit);
        return commit ?? throw new InvalidOperationException($"Ref {name ?? "(default)"} was not found in {origin}.");
    }

    /// <summary>Reads a small catalog file from a commit, or null when absent.</summary>
    public static JsonNode? ReadJson(Commit commit, string path) =>
        commit[path]?.Target is Blob blob && commit[path].Mode != Mode.SymbolicLink
            ? JsonNode.Parse(blob.GetContentText())
            : null;

    /// <summary>Writes the package subtree to a staging folder, skipping links and submodules, within a byte limit.</summary>
    public void Stage(Commit commit, string subPath, string destination, long maxBytes)
    {
        var tree = string.IsNullOrEmpty(subPath) ? commit.Tree
            : commit[subPath]?.Target as Tree ?? throw new InvalidOperationException($"{subPath} is not a folder in {origin}.");
        long total = 0;
        Copy(tree, destination);

        void Copy(Tree folder, string target)
        {
            Directory.CreateDirectory(target);

            foreach (var entry in folder)
            {
                // Git metadata and links never reach the published package.
                if (entry.Mode is Mode.SymbolicLink or Mode.GitLink || entry.Name == ".git") { continue; }

                if (!PathHelper.TryResolveContainedPath(target, entry.Name, out var path))
                {
                    throw new InvalidDataException($"{entry.Path} cannot be stored safely.");
                }

                if (entry.Target is Tree child) { Copy(child, path); continue; }

                var blob = (Blob)entry.Target;
                total += blob.Size;
                if (total > maxBytes) { throw new InvalidDataException($"The plugin exceeds the {maxBytes / 1024 / 1024} MiB size limit."); }

                var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, Share = FileShare.None };

                // Request Unix mode 0777 for Git executables so the host's umask controls who can run them.
                if (!OperatingSystem.IsWindows() && entry.Mode == Mode.ExecutableFile)
                {
                    options.UnixCreateMode = (UnixFileMode)0x1FF;
                }

                using var source = blob.GetContentStream();
                using var file = File.Open(path, options);
                source.CopyTo(file);
            }
        }
    }

    public void Dispose()
    {
        repository.Dispose();
        TryDelete(directory);
    }

    internal static void TryDelete(string directory)
    {
        // Git marks pack files read-only, which blocks deletion on Windows.
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)) { File.SetAttributes(file, FileAttributes.Normal); }

            Directory.Delete(directory, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

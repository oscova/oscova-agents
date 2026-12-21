using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Users;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Harness;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Memory;
using Oscova.Agents.Policies;
using Oscova.Agents.Secrets;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>Finds, reads, saves and deletes encrypted Markdown documents in any folder the run may use.</summary>
public sealed class KnowledgeToolset(
    string userId,
    string operatorId,
    IContentProtector protector,
    IUserDirectoryService userDirectories,
    IUserFileBackupService fileBackups,
    Func<IReadOnlyList<AllowedDirectory>> workspaceResolver,
    ILogger<KnowledgeToolset> logger) : IAgentToolset
{
    internal Action<string>? Changed { get; init; }
    internal Action<string>? ConceptRead { get; init; }
    private const int PageSize = 20;
    private const string FolderDescription = "Knowledge base root folder, such as /workspace/knowledge/memory. Topic paths go in document.";
    private const string DocumentDescription = "Document ID without .md, such as people/sam.";

    /// <summary>Lists one page of documents that match the query words and frontmatter values.</summary>
    [DisplayName("find")]
    [AgentTool]
    [Description("Find documents in a knowledge folder and its subfolders.\nquery matches words, best match first.\nwhere keeps documents whose frontmatter equals every given value.\nReturns 20 rows per page, each with its ID and frontmatter.")]
    public Task<string> FindAsync(
        [Description(FolderDescription)][WorkspacePath(Access = WorkspacePathAccess.Read)] string folder,
        [Description("Words to match. Omit to list every document.")] string? query = null,
        [Description("Frontmatter values to match, such as {\"state\": \"open\"}.")] IReadOnlyDictionary<string, object?>? where = null,
        [Description("Rows to skip for the next page. Default 0.")] int offset = 0,
        CancellationToken ct = default) => ExecuteAsync("find", async () =>
    {
        var documents = await OpenStore(folder, WorkspacePathAccess.Read).FindAsync(query, where, ct).ConfigureAwait(false);
        if (documents.Count == 0) { return "No matching documents."; }

        offset = Math.Max(offset, 0);
        // The store writes generated itself, so rows show only the fields agents and users set.
        var rows = documents.Skip(offset).Take(PageSize).Select(document => "- " + string.Join(" | ",
            document.Frontmatter.Where(field => field.Key != "generated").Select(field => $"{field.Key}: {FieldText(field.Value)}")
                .Prepend($"id: {document.Id}")));
        var remaining = documents.Count - offset - PageSize;
        return string.Join('\n', rows) + (remaining > 0 ? $"\n{remaining} more. Call find with offset {offset + PageSize}." : string.Empty);
    }, ct);

    /// <summary>Reads one document, or the folder index when no document is given.</summary>
    [DisplayName("read")]
    [AgentTool]
    [Description("Read one knowledge document, or the folder index when document is omitted.\nA topic's index is document <topic>/index.")]
    public Task<string> ReadAsync(
        [Description(FolderDescription)][WorkspacePath(Access = WorkspacePathAccess.Read)] string folder,
        [Description(DocumentDescription + " Omit for the folder index.")] string? document = null,
        CancellationToken ct = default) => ExecuteAsync("read", async () =>
            await OpenStore(folder, WorkspacePathAccess.Read).ReadAsync(document, ct).ConfigureAwait(false)
            ?? throw new ToolFailureException("document was not found.", "Read the folder index or find the document ID."), ct);

    /// <summary>Creates a document, changes its frontmatter, or appends to or replaces its body.</summary>
    [DisplayName("save")]
    [AgentTool]
    [Description("Create or change one knowledge document. The folder indexes refresh.\nWithout content, only the given frontmatter fields of an existing document change.\nA new document needs content and a frontmatter type.\nContent for an existing document needs mode append, which adds it to the end, or mode replace, which replaces the body.\nGiven frontmatter applies in every mode.\nMaximum document: 524288 UTF-8 bytes.")]
    public Task<string> SaveAsync(
        [Description(FolderDescription)][WorkspacePath(Access = WorkspacePathAccess.Write)] string folder,
        [Description(DocumentDescription)] string document,
        [Description("Frontmatter fields to set, such as type, title and description.")] IReadOnlyDictionary<string, object?>? frontmatter = null,
        [Description("Markdown body text.")] string? content = null,
        [Description("append or replace. Needed only when content goes to an existing document.")] string? mode = null,
        CancellationToken ct = default) => ExecuteAsync("save", async () =>
    {
        var store = OpenStore(folder, WorkspacePathAccess.Write);
        var id = store.ResolveConceptId(document);
        frontmatter ??= new Dictionary<string, object?>();
        if (content is null) { return await store.UpdateAsync(id, frontmatter, ct).ConfigureAwait(false); }

        if (await store.ReadConceptAsync(id, ct).ConfigureAwait(false) is null)
        {
            return await store.SaveAsync(id, frontmatter, content, ct).ConfigureAwait(false);
        }

        return mode?.Trim().ToLowerInvariant() switch
        {
            "append" => await store.AppendAsync(id, frontmatter, content, ct).ConfigureAwait(false),
            "replace" => await store.SaveAsync(id, frontmatter, content, ct).ConfigureAwait(false),
            _ => throw new ToolFailureException($"{id} already exists, so nothing was saved.",
                "Pass mode append to add content to the end, or mode replace to replace the body.")
        };
    }, ct);

    /// <summary>Deletes one document, the documents matching frontmatter values, or every document in the folder.</summary>
    [DisplayName("delete")]
    [AgentTool]
    [Description("Delete knowledge documents. The folder indexes refresh.\nSupply exactly one: document, where, or all true.\nall deletes every document in the folder and its subfolders.\nIf the user rejects the call, stop. Do not retry.")]
    [ToolPolicy(ApprovalMode = ToolApprovalMode.RequireApproval)]
    public Task<string> DeleteAsync(
        [Description(FolderDescription)][WorkspacePath(Access = WorkspacePathAccess.Write)] string folder,
        [Description(DocumentDescription)] string? document = null,
        [Description("Deletes documents whose frontmatter equals every given value.")] IReadOnlyDictionary<string, object?>? where = null,
        [Description("true deletes every document.")] bool all = false,
        CancellationToken ct = default) => ExecuteAsync("delete", async () =>
    {
        var scopes = (string.IsNullOrWhiteSpace(document) ? 0 : 1) + (where is { Count: > 0 } ? 1 : 0) + (all ? 1 : 0);
        if (scopes != 1) { throw new ToolFailureException("Supply exactly one of document, where or all."); }

        var store = OpenStore(folder, WorkspacePathAccess.Write);
        if (all) { return await store.DeleteAllAsync(null, snapshot: false, ct).ConfigureAwait(false); }

        if (document is not null) { return await store.DeleteAsync(store.ResolveConceptId(document), ct).ConfigureAwait(false); }

        var matches = await store.FindAsync(null, where, ct).ConfigureAwait(false);
        var historyIncomplete = false;
        foreach (var match in matches)
        {
            var result = await store.DeleteAsync(match.Id, ct).ConfigureAwait(false);
            historyIncomplete |= result.EndsWith(EncryptedKnowledgeStore.IndexHistoryWarning, StringComparison.Ordinal);
        }

        return $"Deleted {matches.Count} documents." + (historyIncomplete ? EncryptedKnowledgeStore.IndexHistoryWarning : "");
    }, ct);

    /// <summary>Returns whether the folder or its subfolders hold a document whose frontmatter equals every given value.</summary>
    internal async Task<bool> ExistsAsync(string folder, IDictionary<string, object>? where = null)
    {
        var filter = where?.ToDictionary(field => field.Key, field => (object?)field.Value);
        var documents = await OpenStore(folder, WorkspacePathAccess.Read).FindAsync(null, filter, default).ConfigureAwait(false);
        return documents.Count > 0;
    }

    // The folder resolves through the run's allowed folders, and its key is the one the encrypted file tools use there.
    private EncryptedKnowledgeStore OpenStore(string folder, WorkspacePathAccess access)
    {
        var root = PathHelper.ResolveAuthorizedHostPath(folder, workspaceResolver(), access);
        var protection = OperatorVaultAccess.GetProtection(userId, operatorId, root);
        return new EncryptedKnowledgeStore(userId, userDirectories.GetUserDirectoryPath(userId), root,
            UserFileLimits.MaxEditSizeBytes, fileBackups, protector, protection.KeyOwner, protection.Purpose)
        { Changed = Changed, ConceptRead = ConceptRead };
    }

    private static string FieldText(object? value) => value switch
    {
        string text => text.ReplaceLineEndings(" "),
        IEnumerable items => "[" + string.Join(", ", items.Cast<object?>().Select(FieldText)) + "]",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private async Task<string> ExecuteAsync(string operation, Func<Task<string>> action, CancellationToken ct)
    {
        try { return await action().ConfigureAwait(false); }
        catch (ToolFailureException) { throw; }
        catch (AgentMemoryValidationException ex) { throw new ToolFailureException(ex.Message); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (UnauthorizedAccessException)
        {
            throw new ToolFailureException("folder is outside your allowed folders, or read-only for a change.", "Use a folder listed in Workspace Access.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Knowledge operation {Operation} failed for user {UserId}", operation, userId);
            throw new ToolFailureException($"Knowledge {operation} is temporarily unavailable. Check the Assistant log.");
        }
    }
}

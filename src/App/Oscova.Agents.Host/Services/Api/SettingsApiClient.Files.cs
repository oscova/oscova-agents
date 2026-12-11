using System.Net;
using Microsoft.AspNetCore.Components.Forms;
using Oscova.Agents.Core.ApiContracts.Files;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Users;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Host.Constants;

namespace Oscova.Agents.Host.Services.Api;

public sealed partial class SettingsApiClient
{
    public async Task<FileDirectoryListing> ListFilesAsync(string? path, FileRoot root = FileRoot.Home, CancellationToken ct = default)
    {
        return await httpClient.GetFromJsonAsync<FileDirectoryListing>(ApiRoutes.Files.WithRoot(ApiRoutes.Files.List(path), root), ct)
            .ConfigureAwait(false) ?? throw new InvalidDataException("The server returned no directory listing.");
    }

    public Task CreateDirectoryAsync(string? path, string name, FileRoot root = FileRoot.Home, CancellationToken ct = default) =>
        PostFileActionAsync(ApiRoutes.Files.Directories, root, new CreateDirectoryRequest { Path = path, Name = name }, ct);

    public Task CreateFileAsync(string? path, string name, string? content = null, FileRoot root = FileRoot.Home, CancellationToken ct = default) =>
        PostFileActionAsync(ApiRoutes.Files.Documents, root, new CreateFileRequest { Path = path, Name = name, Content = content }, ct);

    public Task RenameAsync(string path, string name, FileRoot root, CancellationToken ct = default) =>
        PostFileActionAsync(ApiRoutes.Files.Rename, root, new CreateDirectoryRequest { Path = path, Name = name }, ct);

    public Task TransferAsync(FileSelectionRequest selection, FileRoot root, bool move, CancellationToken ct = default) =>
        PostFileActionAsync(move ? ApiRoutes.Files.Move : ApiRoutes.Files.Copy, root, selection, ct);

    public Task DeleteSelectionAsync(IReadOnlyList<string> paths, FileRoot root, CancellationToken ct = default) =>
        PostFileActionAsync(ApiRoutes.Files.DeleteSelection, root, new FileSelectionRequest(paths), ct);

    private async Task PostFileActionAsync<T>(string route, FileRoot root, T request, CancellationToken ct)
    {
        using var response = await httpClient.PostAsJsonAsync(ApiRoutes.Files.WithRoot(route, root), request, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);
    }

    public async Task UploadFileAsync(string? path, IBrowserFile file, FileRoot root = FileRoot.Home, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        if (!string.IsNullOrWhiteSpace(path))
        {
            form.Add(new StringContent(path), "Path");
        }

        var stream = file.OpenReadStream(UserFileLimits.MaxUploadSizeBytes, ct);
        await using (stream.ConfigureAwait(false))
        {
            using var fileContent = new StreamContent(stream);
            form.Add(fileContent, "File", file.Name);

            using var response = await httpClient.PostAsync(ApiRoutes.Files.WithRoot(ApiRoutes.Files.Upload, root), form, ct).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
        }
    }

    public Task<Stream> DownloadFileAsync(string path, FileRoot root = FileRoot.Home, CancellationToken ct = default)
    {
        return httpClient.GetStreamAsync(ApiRoutes.Files.WithRoot(ApiRoutes.Files.Download(path), root), ct);
    }

    public async Task<FileTextDocument> ReadFileTextAsync(string path, FileRoot root = FileRoot.Home, CancellationToken ct = default)
    {
        using var response = await httpClient.GetAsync(ApiRoutes.Files.WithRoot(ApiRoutes.Files.Text(path), root), ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) { throw new FileNotFoundException("File not found.", path); }

        await EnsureSuccessAsync(response).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<FileTextDocument>(ct).ConfigureAwait(false) ?? new FileTextDocument();
    }

    public async Task WriteFileTextAsync(string path, string content, bool encrypt, FileRoot root = FileRoot.Home, CancellationToken ct = default)
    {
        using var response = await httpClient.PutAsJsonAsync(
            ApiRoutes.Files.WithRoot(ApiRoutes.Files.TextWrite, root),
            new WriteFileTextRequest { Path = path, Content = content, Encrypt = encrypt },
            ct).ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FileBackupSummary>> ListFileBackupsAsync(string path, CancellationToken ct = default)
    {
        return await httpClient.GetFromJsonAsync<List<FileBackupSummary>>(ApiRoutes.Files.Backups(path), ct).ConfigureAwait(false) ?? [];
    }

    public async Task<FileBackupTextDocument> ReadFileBackupTextAsync(string path, string backupId, CancellationToken ct = default)
    {
        return await httpClient.GetFromJsonAsync<FileBackupTextDocument>(ApiRoutes.Files.BackupText(path, backupId), ct)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("Backup response was empty.");
    }

    public async Task<FileHistoryDirectory> ReadHistoryDirectoryAsync(string path, CancellationToken ct = default) =>
        await httpClient.GetFromJsonAsync<FileHistoryDirectory>(ApiRoutes.Files.HistoryDirectory(path), ct)
            .ConfigureAwait(false) ?? throw new InvalidDataException("The server returned no file history listing.");

    public async Task ClearFileHistoryAsync(CancellationToken ct = default)
    {
        using var response = await httpClient.DeleteAsync(ApiRoutes.Files.History, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);
    }

    public async Task RestoreFileBackupAsync(string path, string backupId, string? destination = null, bool replace = false,
        CancellationToken ct = default)
    {
        using var response = await httpClient.PostAsync(ApiRoutes.Files.RestoreBackup(path, backupId, destination, replace), content: null, ct)
            .ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Conflict) { response.EnsureSuccessStatusCode(); }

        await EnsureSuccessAsync(response).ConfigureAwait(false);
    }

    /// <summary>Gets safe provider and per-file status for the current user's Library index.</summary>
    public async Task<LibraryIndexView> GetLibraryIndexAsync(CancellationToken ct = default)
    {
        return await httpClient.GetFromJsonAsync<LibraryIndexView>(ApiRoutes.Files.LibraryIndex, ct)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("Library index response was empty.");
    }
}

using Microsoft.AspNetCore.Mvc;
using Oscova.Agents.Core.ApiContracts.Files;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Host.Server.Controllers;

public sealed partial class FilesController
{
    [HttpPost("copy")]
    public Task<IActionResult> CopySelection(FileSelectionRequest request, CancellationToken ct, [FromQuery] FileRoot root = FileRoot.Home) =>
        TransferAsync(request, root, move: false, null, ct);

    [HttpPost("move")]
    public Task<IActionResult> MoveSelection(FileSelectionRequest request, CancellationToken ct, [FromQuery] FileRoot root = FileRoot.Home) =>
        TransferAsync(request, root, move: true, null, ct);

    [HttpPost("rename")]
    public Task<IActionResult> Rename(CreateDirectoryRequest request, CancellationToken ct, [FromQuery] FileRoot root = FileRoot.Home)
    {
        var path = request.Path ?? string.Empty;
        return TransferAsync(new FileSelectionRequest([path], Path.GetDirectoryName(path)), root, move: true, request.Name, ct);
    }

    [HttpPost("delete")]
    public async Task<IActionResult> DeleteSelection(FileSelectionRequest request, CancellationToken ct, [FromQuery] FileRoot root = FileRoot.Home)
    {
        var scope = await GetUserScopeAsync(ct);
        try
        {
            var rootPath = RootPath(scope.UserId, root);
            var sources = FileTransferService.SelectSources(rootPath, root, request.Paths, forTransfer: false);
            ct.ThrowIfCancellationRequested();

            foreach (var fullPath in sources)
            {
                var path = FileExplorerPolicy.Relative(rootPath, fullPath);
                if (Directory.Exists(fullPath)) { await userDirectoryService.DeleteDirectoryAsync(scope.UserId, path, root); }
                else { await userDirectoryService.DeleteFileAsync(scope.UserId, path, root); }

                if (root == FileRoot.Home) { await HandleFileMutationAsync(scope, path); }
            }

            return NoContent();
        }
        catch (Exception ex) when (TryCreateProblem(ex, out var result)) { return result; }
    }

    private async Task<IActionResult> TransferAsync(FileSelectionRequest request, FileRoot root, bool move, string? name, CancellationToken ct)
    {
        var scope = await GetUserScopeAsync(ct);
        try
        {
            var rootPath = RootPath(scope.UserId, root);
            var transfers = FileTransferService.Transfer(rootPath, root, request.Paths, request.Destination ?? "",
                move, request.Replace, name, ct);

            if (root == FileRoot.Home)
            {
                foreach (var (source, target) in transfers)
                {
                    if (move) { await HandleFileMutationAsync(scope, FileExplorerPolicy.Relative(rootPath, source)); }

                    await HandleFileMutationAsync(scope, FileExplorerPolicy.Relative(rootPath, target));
                }
            }

            return NoContent();
        }
        catch (IOException ex) when (ex is not FileNotFoundException and not DirectoryNotFoundException) { return Conflict(ex.Message); }
        catch (Exception ex) when (TryCreateProblem(ex, out var result)) { return result; }
    }

    private string RootPath(string userId, FileRoot root) =>
        root == FileRoot.Shared ? userDirectoryService.GetSharedDirectoryPath() : userDirectoryService.GetUserDirectoryPath(userId);

    private string CanonicalPath(string userId, FileRoot root, string path)
    {
        var rootPath = RootPath(userId, root);
        return FileExplorerPolicy.Relative(rootPath, FileExplorerPolicy.Resolve(root, rootPath, path));
    }

    private void RequireDestination(string userId, FileRoot root, string? path, bool createFolder = false)
    {
        var folder = CanonicalPath(userId, root, path ?? string.Empty);
        if (!(createFolder ? FileExplorerPolicy.CanCreateFolder(root, folder) : FileExplorerPolicy.CanReceiveFiles(root, folder)))
        {
            throw new UnauthorizedAccessException("Choose a writable destination folder.");
        }
    }
}

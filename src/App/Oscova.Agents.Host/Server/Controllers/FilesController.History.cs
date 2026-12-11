using Microsoft.AspNetCore.Mvc;
using Oscova.Agents.Core.ApiContracts.Files;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Secrets;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Host.Server.Controllers;

public sealed partial class FilesController
{
    [HttpGet("backups")]
    public async Task<IActionResult> ListBackups(
        [FromQuery] string path,
        CancellationToken ct)
    {
        var userScope = await GetUserScopeAsync(ct);

        try
        {
            var backups = await userFileBackupService.ListBackupsAsync(userScope.UserId, path, ct);
            return Ok(backups.Select(ToSummary).ToList());
        }
        catch (Exception ex) when (TryCreateProblem(ex, out var result))
        {
            return result;
        }
    }

    [HttpGet("backups/text")]
    public async Task<IActionResult> ReadBackupText(
        [FromQuery] string path,
        [FromQuery] string backupId,
        CancellationToken ct)
    {
        var userScope = await GetUserScopeAsync(ct);

        try
        {
            var backup = await userFileBackupService.ReadBackupAsync(userScope.UserId, path, backupId, ct);

            // Decrypt only the preview so stored snapshots and restoration retain the original ciphertext.
            EncryptedFileContent.TryDecrypt(userScope.UserId, backup.Entry.RelativePath, backup.Content, protector, out var visibleContent);

            return Ok(new FileBackupTextDocument
            {
                Backup = ToSummary(backup.Entry),
                Content = visibleContent
            });
        }
        catch (Exception ex) when (TryCreateProblem(ex, out var result))
        {
            return result;
        }
    }

    [HttpPost("backups/restore")]
    public async Task<IActionResult> RestoreBackup(
        [FromQuery] string path,
        [FromQuery] string backupId,
        CancellationToken ct,
        [FromQuery] string? destination = null,
        [FromQuery] bool replace = false)
    {
        var scope = await GetUserScopeAsync(ct);

        try
        {
            var original = CanonicalPath(scope.UserId, FileRoot.Home, path);
            var target = string.IsNullOrWhiteSpace(destination) ? original : CanonicalPath(scope.UserId, FileRoot.Home, destination);
            FileNameValidator.ThrowIfInvalid(Path.GetFileName(target));

            var parent = PathHelper.ToSlashSeparatedRelativePath(Path.GetDirectoryName(target) ?? "");
            if (!FileExplorerPolicy.CanReceiveFiles(FileRoot.Home, parent))
            {
                // Restoring an existing private knowledge note in place uses its normal edit permission.
                var root = RootPath(scope.UserId, FileRoot.Home);
                var live = Path.Combine(root, target);
                if (!PathHelper.ArePathsEqual(Path.Combine(root, original), live) || !System.IO.File.Exists(live) ||
                    !await personalKnowledge.ContainsAsync(scope.UserId, live, null, ct))
                {
                    throw new UnauthorizedAccessException("Choose a writable destination folder.");
                }
            }

            var (_, archived) = await userFileBackupService.RestoreToAsync(scope.UserId, path, backupId, target, replace, ct);
            await HandleFileMutationAsync(scope, target);
            return archived ? NoContent() : StatusCode(StatusCodes.Status500InternalServerError, "File restored, but its history could not be updated.");
        }
        catch (IOException ex) when (ex is not FileNotFoundException and not DirectoryNotFoundException) { return Conflict(ex.Message); }
        catch (Exception ex) when (TryCreateProblem(ex, out var result))
        {
            return result;
        }
    }

    [HttpGet("backups/directory")]
    public IActionResult HistoryDirectory([FromQuery] string? path, CancellationToken ct)
    {
        try { return Ok(userFileBackupService.ListDirectory(GetUserId(), path, ct)); }
        catch (Exception ex) when (TryCreateProblem(ex, out var result)) { return result; }
    }

    [HttpDelete("backups")]
    public async Task<IActionResult> ClearHistory(CancellationToken ct)
    {
        try
        {
            await userFileBackupService.ClearAsync(GetUserId(), ct);
            return NoContent();
        }
        catch (Exception ex) when (TryCreateProblem(ex, out var result)) { return result; }
    }
}

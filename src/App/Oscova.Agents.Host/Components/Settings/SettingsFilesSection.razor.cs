using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Host.Components.Dialogs;
using Oscova.Agents.Host.Components.Dialogs.Settings;
using Oscova.Agents.Host.Localization;
using Oscova.Agents.Host.Services.UI;

namespace Oscova.Agents.Host.Components.Settings;

public partial class SettingsFilesSection
{
    private void Select(string path, bool selected)
    {
        if (IsInteractionDisabled) { return; }

        if (selected) { _selected.Add(path); }
        else { _selected.Remove(path); }
    }

    private async Task RenameAsync(FileSystemEntry entry, string path)
    {
        if (IsInteractionDisabled) { return; }

        var root = _root;
        var result = await DialogService.ShowAsync<CreateFileSystemItemDialog, string>(new Dictionary<string, object?>
        {
            ["IsDirectory"] = entry.IsDirectory,
            ["Name"] = entry.Name,
            ["Rename"] = (Func<string, Task>)(name => SettingsApiClient.RenameAsync(path, name, root))
        });

        if (result.IsCancelled) { return; }

        ToastService.Show(Loc[SettingsTextKeys.FilesRenamed], ToastType.Success);
        await LoadEntriesAsync();
    }

    private async Task TransferAsync(string[] paths, bool move)
    {
        if (IsInteractionDisabled) { return; }

        var result = await DialogService.ShowAsync<FileDestinationDialog>(new Dictionary<string, object?>
        {
            ["Root"] = _root,
            ["Directory"] = _currentPath,
            ["Paths"] = paths,
            ["Move"] = move
        });

        if (result == DialogResult.Ok)
        {
            ToastService.Show(Loc[move ? SettingsTextKeys.FilesMoved : SettingsTextKeys.FilesCopied], ToastType.Success);
            await LoadEntriesAsync();
        }
    }

    private async Task DeleteAsync(string[] paths)
    {
        if (IsInteractionDisabled) { return; }

        var root = _root;
        var confirmed = await DialogService.ShowAsync<ConfirmDialog>(new Dictionary<string, object?>
        {
            ["Title"] = Loc[SettingsTextKeys.FilesDeleteConfirmTitle].Value,
            ["Message"] = Loc[SettingsTextKeys.FilesDeleteItems, string.Join(", ", paths.Select(Path.GetFileName))].Value,
            ["ConfirmLabel"] = CommonLoc[CommonTextKeys.Delete].Value,
            ["Destructive"] = true
        });

        if (confirmed != DialogResult.Ok) { return; }

        await RunAsync(value => _isBusy = value, async () =>
        {
            await SettingsApiClient.DeleteSelectionAsync(paths, root);
            ToastService.Show(Loc[SettingsTextKeys.FilesDeleted], ToastType.Success);
            await LoadEntriesAsync();
        });
    }

    private async Task OpenHistoryAsync()
    {
        if (IsInteractionDisabled) { return; }

        var result = await DialogService.ShowAsync<FileHistoryDirectoryDialog>(
            new Dictionary<string, object?> { ["Directory"] = _currentPath });
        if (result == DialogResult.Ok) { await LoadEntriesAsync(); }
    }
}

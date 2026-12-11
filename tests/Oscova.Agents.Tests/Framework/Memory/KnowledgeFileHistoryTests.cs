using Microsoft.Extensions.Logging.Abstractions;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Memory;
using Oscova.Agents.Secrets;

namespace Oscova.Agents.Tests.Framework.Memory;

/// <summary>Exercises saved versions through the knowledge writer and its real disk archive.</summary>
[Trait("Feature", "FilesExplorer")]
public sealed class KnowledgeFileHistoryTests : IDisposable
{
    private const string Bundle = "workspace/knowledge/preferences";
    private const string Note = Bundle + "/updates.md.enc";
    private readonly string _root = Directory.CreateTempSubdirectory("oscova-knowledge-history-").FullName;
    private readonly string _user = Guid.NewGuid().ToString();
    private readonly PassThroughContentProtector _protector = new();
    private readonly UserFileBackupService _history;
    private readonly EncryptedKnowledgeStore _store;
    private readonly Dictionary<string, object?> _metadata = new() { ["type"] = "Preference" };

    public KnowledgeFileHistoryTests()
    {
        _history = new UserFileBackupService(_ => _root, _ => true, 512 * 1024, NullLogger<UserFileBackupService>.Instance);
        _store = new EncryptedKnowledgeStore(_user, _root, Bundle, 512 * 1024, _history, _protector);
    }

    [Fact]
    public async Task CreateChangeAndIdenticalSave_RetainOnlyCommittedChanges()
    {
        await _store.SaveAsync("updates", _metadata, "Weekly");
        var first = Assert.Single(await _history.ListBackupsAsync(_user, Note));
        Assert.Equal(await File.ReadAllTextAsync(Path.Combine(_root, Note)), (await _history.ReadBackupAsync(_user, Note, first.Id)).Content);

        await _store.SaveAsync("updates", _metadata, "Daily");
        var changed = await _history.ListBackupsAsync(_user, Note);
        var live = await File.ReadAllTextAsync(Path.Combine(_root, Note));
        Assert.Equal(2, changed.Count);
        Assert.Equal(live, (await _history.ReadBackupAsync(_user, Note, changed[0].Id)).Content);

        await _store.SaveAsync("updates", _metadata, "Daily");
        Assert.Equal(live, await File.ReadAllTextAsync(Path.Combine(_root, Note)));
        Assert.Equal(changed, await _history.ListBackupsAsync(_user, Note));

        await _store.DeleteAsync("updates");
        Assert.False(File.Exists(Path.Combine(_root, Note)));
        Assert.Equal(changed, await _history.ListBackupsAsync(_user, Note));
    }

    [Fact]
    public async Task ReusedPath_RecordsIncomingLiveContentsBeforeTheirFirstChange()
    {
        await _store.SaveAsync("updates", _metadata, "Original occupant");
        var former = Assert.Single(await _history.ListBackupsAsync(_user, Note));
        await _store.SaveAsync("incoming", _metadata, "Incoming occupant");
        var other = Bundle + "/incoming.md.enc";
        var incoming = await _history.ListBackupsAsync(_user, other);
        var incomingBytes = await File.ReadAllTextAsync(Path.Combine(_root, other));
        File.Move(Path.Combine(_root, other), Path.Combine(_root, Note), overwrite: true);

        await _store.SaveAsync("updates", _metadata, "Edited occupant");

        var versions = await _history.ListBackupsAsync(_user, Note);
        Assert.Equal(3, versions.Count);
        Assert.Equal(former.Id, versions[2].Id);
        Assert.Equal(incomingBytes, (await _history.ReadBackupAsync(_user, Note, versions[1].Id)).Content);
        Assert.Equal(incoming, await _history.ListBackupsAsync(_user, other));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteUntrackedDocument_CreatesNoVersion(bool bulk)
    {
        await _store.SaveAsync("updates", _metadata, "Older file");
        var historyRoot = Path.Combine(_root, "file-history");
        if (Directory.Exists(historyRoot)) { Directory.Delete(historyRoot, recursive: true); }

        if (bulk) { await _store.DeleteAllAsync(null, snapshot: false); }
        else { await _store.DeleteAsync("updates"); }

        Assert.False(File.Exists(Path.Combine(_root, Note)));
        Assert.Empty(await _history.ListBackupsAsync(_user, Note));
    }

    [Fact]
    public async Task ArchiveUnavailableAfterCreate_ReportsSavedFileAndFinishesIndex()
    {
        await File.WriteAllTextAsync(Path.Combine(_root, "file-history"), "Occupied by a file");
        var changed = new List<string>();
        var store = new EncryptedKnowledgeStore(_user, _root, Bundle, 512 * 1024, _history, _protector) { Changed = changed.Add };

        var result = await store.SaveAsync("updates", _metadata, "Monthly");

        Assert.Contains("history", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Monthly", await store.ReadAsync("updates"));
        Assert.Contains("updates.md", await store.ReadAsync());
        Assert.Contains(Path.Combine(_root, Note.Replace('/', Path.DirectorySeparatorChar)), changed);
    }

    [Fact]
    public async Task UnavailableArchiveInPopulatedBundle_LeavesConceptAndIndexConsistent()
    {
        await _store.SaveAsync("existing", _metadata, "Existing note");
        var archive = Path.Combine(_root, "file-history");
        Directory.Move(archive, Path.Combine(_root, "saved-history"));
        await File.WriteAllTextAsync(archive, "History storage unavailable");
        var index = await _store.ReadAsync();

        await Assert.ThrowsAnyAsync<IOException>(() => _store.SaveAsync("updates", _metadata, "Monthly"));
        Assert.False(File.Exists(Path.Combine(_root, Note)));
        Assert.Equal(index, await _store.ReadAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteWithUnavailableArchive_RefreshesIndexAndReportsWarning(bool all)
    {
        await _store.SaveAsync("updates", _metadata, "Monthly");
        var archive = Path.Combine(_root, "file-history");
        Directory.Move(archive, Path.Combine(_root, "saved-history"));
        await File.WriteAllTextAsync(archive, "History storage unavailable");
        var changed = new List<string>();
        var store = new EncryptedKnowledgeStore(_user, _root, Bundle, 512 * 1024, _history, _protector) { Changed = changed.Add };

        var result = all ? await store.DeleteAllAsync(null, snapshot: false) : await store.DeleteAsync("updates");

        Assert.Contains("history", result, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(_root, Note)));
        Assert.DoesNotContain("updates.md", await store.ReadAsync());
        Assert.Single(changed);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}

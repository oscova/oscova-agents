using Oscova.Agents.Templating;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Tests.Framework.Templating;

public sealed class PromptTemplateRendererTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("oscova-template-").FullName;
    private readonly string _outside = Directory.CreateTempSubdirectory("oscova-template-outside-").FullName;

    public PromptTemplateRendererTests()
    {
        File.WriteAllText(Path.Combine(_root, "log.txt"), string.Join('\n', Enumerable.Range(1, 10).Select(line => $"line {line}")) + "\n");
        File.WriteAllText(Path.Combine(_root, "notes.md.enc"), "sealed");
        File.WriteAllText(Path.Combine(_root, "broken.md.enc"), "unreadable");
        File.WriteAllText(Path.Combine(_root, "template.txt"), "{{ read_file \"/workspace/default/log.txt\" }}");
        File.WriteAllText(Path.Combine(_outside, "secret.txt"), "secret");
    }

    [Theory]
    [InlineData("{{ read_file \"/workspace/default/log.txt\" limit: 2 }}", "line 1\nline 2")]
    [InlineData("{{ read_file \"/workspace/default/log.txt\" offset: 9 }}", "line 9\nline 10")]
    [InlineData("{{ read_file \"/workspace/default/log.txt\" offset: -2 }}", "line 9\nline 10")]
    [InlineData("{{ read_file \"/workspace/default/log.txt\" limit: 1 offset: -3 }}", "line 8")]
    [InlineData("[{{ read_file \"/workspace/default/missing.txt\" }}]", "[]")]
    public async Task ReadFile_SelectsLinesOrRendersEmpty(string template, string expected)
    {
        Assert.Equal(expected, await PromptTemplateRenderer.RenderAsync(template, new { }, CreateContext()));
    }

    [Fact]
    public async Task ReadFile_OutsideAllowedFolders_RendersEmpty()
    {
        var template = $"[{{{{ read_file \"{Path.Combine(_outside, "secret.txt").Replace('\\', '/')}\" }}}}]";

        Assert.Equal("[]", await PromptTemplateRenderer.RenderAsync(template, new { }, CreateContext()));
    }

    [Fact]
    public async Task ReadEncryptedFile_DecryptsOrRendersEmptyWhenUndecryptable()
    {
        var rendered = await PromptTemplateRenderer.RenderAsync(
            "{{ read_enc_file \"/workspace/default/notes.md.enc\" }}|{{ read_enc_file \"/workspace/default/broken.md.enc\" }}",
            new { }, CreateContext());

        Assert.Equal("opened sealed|", rendered);
    }

    [Fact]
    public async Task ReadFile_ReturnedTemplateText_StaysLiteral()
    {
        var rendered = await PromptTemplateRenderer.RenderAsync("{{ read_file \"/workspace/default/template.txt\" }}", new { }, CreateContext());

        Assert.Equal("{{ read_file \"/workspace/default/log.txt\" }}", rendered);
    }

    [Fact]
    public async Task Render_WithoutAllowedFolders_RendersFileReadsEmpty()
    {
        var rendered = await PromptTemplateRenderer.RenderAsync("[{{ read_file \"/workspace/default/log.txt\" }}] {{ name }}", new { name = "title" });

        Assert.Equal("[] title", rendered);
    }

    [Fact]
    public async Task CurrentDate_UsesClockTimeZone_AndMovesByDays()
    {
        // 23:30 UTC is already the next day at UTC+2.
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 6, 23, 30, 0, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("plus-two", TimeSpan.FromHours(2), "plus-two", "plus-two"));

        var rendered = await PromptTemplateRenderer.RenderAsync("{{ current_date }} {{ current_date days: -1 }}", new { },
            new PromptTemplateContext(clock));

        Assert.Equal("2026-12-07 2026-12-06", rendered);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        Directory.Delete(_outside, recursive: true);
    }

    private PromptTemplateContext CreateContext() => new(
        TimeProvider.System,
        () => [new AllowedDirectory(_root, "default", DirectorySourceKind.LocalPath, WorkspaceAccessMode.ReadWrite, AgentPath: "/workspace/default")],
        path => File.ReadAllText(path) == "sealed" ? "opened sealed" : null);

    private sealed class FixedClock(DateTimeOffset now, TimeZoneInfo zone) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => zone;
    }
}

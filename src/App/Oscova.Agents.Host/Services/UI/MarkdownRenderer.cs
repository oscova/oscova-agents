using System.Xml.Linq;
using Markdig;
using Markdig.Extensions.Mathematics;
using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Oscova.Agents.Conversations;
using Oscova.Agents.Host.Artifacts;
using Oscova.Agents.Host.Constants;
using SharpEquations;

namespace Oscova.Agents.Host.Services.UI;

// Single Markdig configuration shared by chat messages and help content.
// Raw HTML is disabled and unsafe link schemes are stripped because the rendered
// output is injected via MarkupString, so untrusted input must not reach the DOM.
public static class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = ApplyBaseline(new MarkdownPipelineBuilder()).Build();

    // Chat replies keep single line breaks so poems, addresses and short lists render as written.
    private static readonly MarkdownPipeline ChatPipeline =
        ApplyBaseline(new MarkdownPipelineBuilder()).UseSoftlineBreakAsHardlineBreak().UseMathematics().Build();

    // Applies the shared baseline: raw HTML disabled, unsafe link schemes stripped,
    // external links forced to open in a new tab. Callers that need extra link
    // handling (e.g. the help panel) build their own pipeline on top of this.
    public static MarkdownPipelineBuilder ApplyBaseline(MarkdownPipelineBuilder builder)
    {
        builder.UseAutoLinks();
        builder.UseDefinitionLists();
        builder.UseEmphasisExtras();
        builder.UseGridTables();
        builder.UsePipeTables();
        builder.UseTaskLists();
        // DisableHtml escapes raw HTML blocks/inline HTML instead of passing them through.
        builder.DisableHtml();
        builder.DocumentProcessed += ProcessTables;
        builder.DocumentProcessed += ProcessLinks;
        return builder;
    }

    public static string ToHtml(string markdown, MarkdownPipeline? pipeline = null) =>
        string.IsNullOrEmpty(markdown) ? string.Empty : Markdown.ToHtml(markdown, pipeline ?? Pipeline);

    /// <summary>Renders file Markdown without automatically fetching images from another origin.</summary>
    internal static string ToFilePreviewHtml(string markdown, Uri pageUri, Func<string, string?>? fileImageUrl = null)
    {
        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var image in document.Descendants<LinkInline>().Where(link => link.IsImage))
        {
            // Image paths are relative to the Markdown file, not the page, so the file's owner maps them to its file route.
            if (fileImageUrl?.Invoke(image.Url ?? string.Empty) is { } fileUrl)
            {
                image.Url = fileUrl;
                continue;
            }

            if (Uri.TryCreate(pageUri, image.Url ?? string.Empty, out var target) && target.Scheme == pageUri.Scheme &&
                string.Equals(target.Authority, pageUri.Authority, StringComparison.OrdinalIgnoreCase)) { continue; }

            // Outside images require a click because browser fetches bypass the server's egress audit.
            RenderImageAsLink(image);
        }

        return Markdown.ToHtml(document, Pipeline);
    }

    /// <summary>Routes assistant file links and images through the owning chat's authorized file endpoints.</summary>
    public static string ToChatHtml(string markdown, ChatThread? thread, string? agentId,
        IReadOnlyList<ThreadArtifact> artifacts, bool isRunActive, int? tableIndex = null, bool inlineBlockControls = false)
    {
        var document = Markdown.Parse(markdown, ChatPipeline);
        foreach (var link in document.Descendants<LinkInline>().ToArray())
        {
            var artifact = thread is null ? null
                : ThreadArtifactProjector.ResolveReference(link.Url, agentId, artifacts, thread.ProjectId is not null);
            if (thread is null || artifact is null)
            {
                if (link.IsImage) { RenderImageAsLink(link); }

                continue;
            }

            var downloadUrl = "/" + ApiRoutes.Chat.ArtifactDownload(thread.Id, artifact.Id);
            var anchor = link;
            if (link.IsImage)
            {
                // Completion changes the URL after the server saves a newly streamed file reference.
                link.Url = "/" + ApiRoutes.Chat.ArtifactContent(thread.Id, artifact.Id) + "?streaming=" + isRunActive;
                link.GetAttributes().AddPropertyIfNotExist("loading", "lazy");
                if (link.Parent is LinkInline) { continue; }

                anchor = new LinkInline(downloadUrl, string.Empty);
                link.ReplaceBy(anchor, false);
                anchor.AppendChild(link);
            }

            anchor.Url = downloadUrl;
            if (!thread.ArchivedAt.HasValue)
            {
                anchor.GetAttributes().AddPropertyIfNotExist("data-chat-artifact", artifact.Id);
            }
            else if (artifact.PreviewKind == ArtifactPreviewKind.DownloadOnly)
            {
                anchor.GetAttributes().AddPropertyIfNotExist("download", artifact.FileName);
            }
            else
            {
                anchor.Url = "/" + ApiRoutes.Chat.ArtifactContent(thread.Id, artifact.Id);
                anchor.GetAttributes().AddPropertyIfNotExist("target", "_blank");
                anchor.GetAttributes().AddPropertyIfNotExist("rel", "noopener");
            }
        }

        // Expanded tables use the same sanitized tree and authorized links as the reply.
        MarkdownObject content = document;
        if (tableIndex is { } index)
        {
            var table = document.Descendants<Table>().ElementAtOrDefault(index);
            if (table is null) { return string.Empty; }

            content = table;
        }

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        ChatPipeline.Setup(renderer);
        renderer.ObjectRenderers.FindExact<HtmlMathInlineRenderer>()!.TryWriters.Add(
            (output, math) => output.EnableHtmlForInline && WriteMath(output, math.Content.ToString(),
                new string(math.Delimiter, math.DelimiterCount)));
        renderer.ObjectRenderers.FindExact<HtmlMathBlockRenderer>()!.TryWriters.Add(
            (output, math) => math.ClosingFencedCharCount > 0 && WriteMath(output, math.Lines.ToString()));

        if (tableIndex is null && inlineBlockControls)
        {
            // Reserve the controls and scroll region in the same render as the block.
            renderer.ObjectWriteBefore += (_, block) =>
            {
                if (block is Table or (CodeBlock and not MathBlock))
                {
                    // An appended chunk keeps the opening source position of an existing block.
                    var kind = block is Table ? "table" : "code";
                    renderer.Write(FormattableString.Invariant($"<div class=\"custom-chat-block\" data-chat-block=\"{kind}-{block.Span.Start}\"><div class=\"custom-chat-block-toolbar\"></div><div class=\"custom-chat-block-scroll\">"));
                }
            };
            renderer.ObjectWriteAfter += (_, block) =>
            {
                if (block is Table or (CodeBlock and not MathBlock)) { renderer.Write("</div></div>"); }
            };
        }

        renderer.Render(content);
        return writer.ToString();
    }

    private static bool WriteMath(HtmlRenderer renderer, string latex, string? inlineDelimiter = null)
    {
        var options = new EquationOptions { Display = inlineDelimiter is null, Strict = true };
        var inlineSource = inlineDelimiter is null ? null : inlineDelimiter + latex + inlineDelimiter;
        if (!Equation.TryParse(latex, EquationFormat.LaTeX, options, out var equation))
        {
            if (inlineSource is null) { return false; }

            renderer.WriteEscape(inlineSource);
            return true;
        }

        // Keep equation layout while leaving links and styling under the chat renderer's control.
        var math = equation.ToMathML();
        math.DescendantsAndSelf().Attributes().Where(attribute => attribute.Name.LocalName is "href" or "style" or "src").Remove();

        if (inlineSource is not null)
        {
            // Table copy uses the source so fractions and exponents survive as plain text.
            math.SetAttributeValue("data-tex", inlineSource);
        }
        else
        {
            renderer.Write("<div class=\"custom-chat-block-scroll\">");
        }

        renderer.Write(math.ToString(SaveOptions.DisableFormatting));
        if (inlineDelimiter is null) { renderer.WriteLine("</div>"); }

        return true;
    }

    // A browser image fetch bypasses the Egress Audit, which records only server calls,
    // so images that are not thread artifacts render as plain links.
    private static void RenderImageAsLink(LinkInline image)
    {
        image.IsImage = false;
        if (image.FirstChild is null) { image.AppendChild(new LiteralInline(image.Url ?? string.Empty)); }
    }

    private static void ProcessTables(MarkdownDocument document)
    {
        foreach (var table in document.Descendants().OfType<Table>())
        {
            var attributes = table.GetAttributes();
            attributes.AddClass("table");
            attributes.AddClass("table-sm");
        }
    }

    // Blanks unsafe URLs and routes external links to a new browser tab.
    private static void ProcessLinks(MarkdownDocument document)
    {
        foreach (var node in document.Descendants())
        {
            string? url = node switch
            {
                LinkInline link => link.Url,
                AutolinkInline autolink => autolink.Url,
                _ => null
            };
            if (url is null)
            {
                continue;
            }

            if (IsUnsafeUrl(url))
            {
                if (node is LinkInline unsafeLink)
                {
                    unsafeLink.Url = string.Empty;
                }
                else if (node is AutolinkInline unsafeAutolink)
                {
                    unsafeAutolink.Url = string.Empty;
                }
            }
            else if (IsExternalUrl(url))
            {
                var attributes = node.GetAttributes();
                attributes.AddPropertyIfNotExist("target", "_blank");
                attributes.AddPropertyIfNotExist("rel", "noopener noreferrer");
            }
        }
    }

    private static bool IsUnsafeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }
        // Browsers ignore whitespace and control characters inside a scheme, so strip them before checking.
        var stripped = url.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).ToArray();
        var normalized = new string(stripped).ToLowerInvariant();
        return normalized.StartsWith("javascript:", StringComparison.Ordinal)
            || normalized.StartsWith("data:", StringComparison.Ordinal)
            || normalized.StartsWith("vbscript:", StringComparison.Ordinal);
    }

    private static bool IsExternalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;
using Scriban;
using Scriban.Runtime;

namespace Oscova.Agents.Templating;

/// <summary>Gives template functions the caller's allowed folders, encrypted-file reading and clock.</summary>
/// <param name="Clock">Supplies the current time and the time zone <c>current_date</c> uses.</param>
/// <param name="AllowedDirectories">Returns the folders file reads may resolve in. Without it, file reads render empty.</param>
/// <param name="ReadEncryptedFile">Decrypts the file at a host path with the key for that path, or returns null.</param>
public sealed record PromptTemplateContext(
    TimeProvider Clock,
    Func<IReadOnlyList<AllowedDirectory>>? AllowedDirectories = null,
    Func<string, string?>? ReadEncryptedFile = null);

/// <summary>Renders Scriban prompt templates with the <c>read_file</c>, <c>read_enc_file</c> and <c>current_date</c> functions.</summary>
public static class PromptTemplateRenderer
{
    private const int DefaultLineLimit = 2000;

    /// <summary>
    /// Parses and renders a Scriban template with the given model.
    /// Returns the original text unchanged if parsing fails.
    /// </summary>
    public static string Render(string template, object model, PromptTemplateContext? context = null)
    {
        if (string.IsNullOrEmpty(template) || !template.Contains("{{"))
        {
            return template;
        }

        var parsed = Template.Parse(template);
        if (parsed.HasErrors)
        {
            return template;
        }

        var functions = new TemplateFunctions(context ?? new PromptTemplateContext(TimeProvider.System));
        var builtIns = new ScriptObject();
        builtIns.Import("read_file", new Func<string, int, int, string>(functions.ReadFile));
        builtIns.Import("read_enc_file", new Func<string, int, int, string>(functions.ReadEncryptedFile));
        builtIns.Import("current_date", new Func<int, string>(functions.CurrentDate));
        var values = new ScriptObject();
        values.Import(model, renamer: member => member.Name);

        // Function results are output text, so file content is never parsed as a template.
        // An unknown value such as {{ agent.id }} renders empty instead of failing the render.
        var templateContext = new TemplateContext { MemberRenamer = member => member.Name, EnableRelaxedTargetAccess = true };
        templateContext.PushGlobal(builtIns);
        templateContext.PushGlobal(values);
        return parsed.Render(templateContext);
    }

    /// <summary>Implements the template functions, which mirror the file read tools.</summary>
    private sealed class TemplateFunctions(PromptTemplateContext context)
    {
        /// <summary>Reads lines of a plain file in the allowed folders, or nothing when it is missing.</summary>
        public string ReadFile(string path, int offset = 1, int limit = DefaultLineLimit) =>
            SelectLines(Resolve(path) is { } hostPath && File.Exists(hostPath) ? FileUtil.ReadAllTextShared(hostPath) : null, offset, limit);

        /// <summary>Reads lines of an encrypted file in the allowed folders, or nothing when it is missing or cannot be decrypted.</summary>
        public string ReadEncryptedFile(string path, int offset = 1, int limit = DefaultLineLimit) =>
            SelectLines(Resolve(path) is { } hostPath && File.Exists(hostPath) ? context.ReadEncryptedFile?.Invoke(hostPath) : null, offset, limit);

        /// <summary>Returns the local date in the clock's time zone as yyyy-MM-dd, moved by a number of days.</summary>
        public string CurrentDate(int days = 0) =>
            DateOnly.FromDateTime(context.Clock.GetLocalNow().DateTime).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private string? Resolve(string path)
        {
            if (context.AllowedDirectories is null) { return null; }

            try { return PathHelper.ResolveAuthorizedHostPath(path, context.AllowedDirectories(), WorkspacePathAccess.Read); }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string SelectLines(string? text, int offset, int limit)
        {
            if (string.IsNullOrEmpty(text)) { return string.Empty; }

            var lines = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
            // A negative offset counts from the end: -100 starts 100 lines before the last line ends.
            var start = offset < 0 ? Math.Max(lines.Length + offset, 0) : Math.Max(offset - 1, 0);
            return string.Join('\n', lines.Skip(start).Take(Math.Max(limit, 0)));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;
using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;
using Scriban.Syntax;

namespace Oscova.Agents.Templating;

/// <summary>Gives template functions the caller's allowed folders, encrypted-file reading and clock.</summary>
/// <param name="Clock">Supplies the current time and the time zone <c>current_date</c> uses.</param>
/// <param name="AllowedDirectories">Returns the folders file reads may resolve in. Without it, file reads render empty.</param>
/// <param name="ReadEncryptedFile">Decrypts the file at a host path with the key for that path, or returns null.</param>
/// <param name="Functions">The registered functions the rendering agent may call. Awaited rendering imports them.</param>
public sealed record PromptTemplateContext(
    TimeProvider Clock,
    Func<IReadOnlyList<AllowedDirectory>>? AllowedDirectories = null,
    Func<string, string?>? ReadEncryptedFile = null,
    IReadOnlyList<TemplateEntry>? Functions = null)
{
    /// <summary>Keeps only the registered functions an agent holding the given tools may call.</summary>
    public PromptTemplateContext ForTools(IEnumerable<string> toolNames) =>
        this with { Functions = Functions?.Where(function => function.IsPermitted(toolNames)).ToArray() };
}

/// <summary>Tells why a run condition was rejected, as a code, a message format and the parts it names.</summary>
/// <param name="Code">One of the codes on <see cref="PromptTemplateRenderer"/>, usable as a localization key suffix.</param>
/// <param name="Format">The English message with numbered placeholders.</param>
/// <param name="Arguments">The rejected part first, then its correction.</param>
public sealed record TemplateConditionError(string Code, string Format, params string[] Arguments)
{
    /// <summary>Gets the English message naming the rejected part and its correction.</summary>
    public string Message => string.Format(CultureInfo.InvariantCulture, Format, [.. Arguments]);
}

/// <summary>Reports that a run condition could not be evaluated. Its message may quote the condition's arguments.</summary>
public sealed class TemplateConditionException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException);

/// <summary>
/// Renders Scriban prompt templates with the <c>read_file</c>, <c>read_enc_file</c> and <c>current_date</c> functions,
/// and checks and evaluates task run conditions.
/// </summary>
public static class PromptTemplateRenderer
{
    private const int DefaultLineLimit = 2000;

    /// <summary>The condition is not one parsable expression.</summary>
    public const string ConditionInvalid = "Invalid";
    /// <summary>The condition names a value or function that is not registered.</summary>
    public const string ConditionUnknownName = "UnknownName";
    /// <summary>The condition calls a function whose required tools the agent lacks.</summary>
    public const string ConditionMissingTool = "MissingTool";
    /// <summary>The condition calls a function with arguments it does not take.</summary>
    public const string ConditionArguments = "Arguments";
    /// <summary>The condition holds a part other than a check, a value, a bracket, <c>!</c>, <c>&amp;&amp;</c> or <c>||</c>.</summary>
    public const string ConditionNotAllowed = "NotAllowed";
    /// <summary>The condition uses a value or function that is not true or false.</summary>
    public const string ConditionNotBoolean = "NotBoolean";

    private static readonly LexerOptions ConditionLexer = new() { Mode = ScriptMode.ScriptOnly };

    /// <summary>Describes the functions every prompt template may call, for lookups that list what a template can use.</summary>
    public static IReadOnlyList<TemplateEntry> BuiltIns { get; } =
        // Only the description leaves here. Rendering binds its own functions to the caller's folders and clock.
        [.. Describe(new(new PromptTemplateContext(TimeProvider.System))).Select(entry => entry with { Function = null })];

    // One table names the built-in functions for the lookup and for rendering.
    private static TemplateEntry[] Describe(TemplateFunctions functions)
    {
        return
        [
            Entry("read_file", "The lines of a plain file in the agent's allowed folders, or nothing when it is missing.",
                "read_file \"/workspace/default/notes.md\"", new Func<string, int, int, string>(functions.ReadFile)),
            Entry("read_enc_file", "The lines of an encrypted file in the agent's allowed folders, or nothing when it is missing.",
                "read_enc_file \"/workspace/knowledge/memory/index.md.enc\"", new Func<string, int, int, string>(functions.ReadEncryptedFile)),
            Entry("current_date", "The user's local date as yyyy-MM-dd, moved by a number of days.",
                "current_date days: -1", new Func<int, string>(functions.CurrentDate))
        ];

        static TemplateEntry Entry(string name, string description, string example, Delegate function) =>
            TemplateEntry.FromFunction(name, description, example, TemplateEntry.BuiltInSource, [], function);
    }

    /// <summary>
    /// Parses and renders a Scriban template with the given model, awaiting the registered functions in the context.
    /// Returns the original text unchanged if parsing fails.
    /// </summary>
    public static async Task<string> RenderAsync(string template, object model, PromptTemplateContext? context = null) =>
        Prepare(template, model, context) is { } prepared
            ? await prepared.Template.RenderAsync(prepared.Context).ConfigureAwait(false)
            : template;

    private static (Template Template, TemplateContext Context)? Prepare(string template, object model, PromptTemplateContext? context)
    {
        if (string.IsNullOrEmpty(template) || !template.Contains("{{"))
        {
            return null;
        }

        var parsed = Template.Parse(template);
        if (parsed.HasErrors)
        {
            return null;
        }

        context ??= new PromptTemplateContext(TimeProvider.System);
        var builtIns = new ScriptObject();
        foreach (var function in Describe(new(context)).Concat(context.Functions ?? []))
        {
            builtIns.Import(function.Name, function.Function!);
        }

        var values = new ScriptObject();
        values.Import(model, renamer: member => member.Name);

        // Function results are output text, so file content is never parsed as a template.
        // An unknown value such as {{ agent.id }} renders empty instead of failing the render.
        var templateContext = new TemplateContext { MemberRenamer = member => member.Name, EnableRelaxedTargetAccess = true };
        templateContext.PushGlobal(builtIns);
        templateContext.PushGlobal(values);
        return (parsed, templateContext);
    }

    /// <summary>
    /// Checks a run condition without running it. The condition is one bare Boolean expression made only of
    /// registered checks and values, brackets, <c>!</c>, <c>&amp;&amp;</c> and <c>||</c>.
    /// </summary>
    /// <param name="expression">The condition text, without template braces.</param>
    /// <param name="entries">Every registered value and function, permitted or not.</param>
    /// <param name="toolNames">The tools of the agent that would run the condition.</param>
    /// <returns>The first problem found, or null when the condition is usable.</returns>
    public static TemplateConditionError? ValidateCondition(string expression, IEnumerable<TemplateEntry> entries, IEnumerable<string> toolNames)
    {
        var parsed = Template.Parse(expression, lexerOptions: ConditionLexer);
        if (parsed.HasErrors)
        {
            return new(ConditionInvalid, "The condition is not a valid expression. {0}", parsed.Messages[0].Message);
        }

        // Parsing accepts several statements and assignments, so the tree itself is checked for the one allowed shape.
        if (parsed.Page?.Body?.Statements is not [ScriptExpressionStatement { Expression: { } root }])
        {
            return NotAllowed(expression.Trim());
        }

        var catalog = entries.ToDictionary(entry => entry.Name, StringComparer.Ordinal);
        var tools = toolNames.ToArray();
        return Check(root);

        // Both sides of every operator are checked, so a mistake in a branch that would not run is still reported.
        TemplateConditionError? Check(ScriptExpression? node) => node switch
        {
            null => NotAllowed(expression.Trim()),
            ScriptNestedExpression nested => Check(nested.Expression),
            ScriptUnaryExpression { Operator: ScriptUnaryOperator.Not } not => Check(not.Right),
            ScriptBinaryExpression { Operator: ScriptBinaryOperator.And or ScriptBinaryOperator.Or } binary => Check(binary.Left) ?? Check(binary.Right),
            ScriptFunctionCall { Target: ScriptVariableGlobal target } call => CheckEntry(target.Name, call),
            ScriptVariableGlobal variable => CheckEntry(variable.Name, null),
            _ => NotAllowed(SourceText(node))
        };

        TemplateConditionError? CheckEntry(string name, ScriptFunctionCall? call)
        {
            if (!catalog.TryGetValue(name, out var entry))
            {
                return new(ConditionUnknownName, "'{0}' is not an available value or function. Use a name from the list of template values and functions.", name);
            }

            if (!entry.IsPermitted(tools))
            {
                return new(ConditionMissingTool, "'{0}' needs these tools on the task's agent: {1}.", name, string.Join(", ", entry.RequiredTools));
            }

            if (entry.ResultType != TemplateEntry.BooleanType)
            {
                return new(ConditionNotBoolean, "'{0}' is not a true or false check. Use it as an argument of a check.", name);
            }

            var fits = entry.Function is { } function
                ? ArgumentsFit(call?.Arguments ?? [], function.Method.GetParameters(), catalog)
                : call is null;
            return fits ? null : new(ConditionArguments, "'{0}' has the wrong arguments. Write it as {1}, for example {2}.", name, entry.Signature, entry.Example);
        }

        TemplateConditionError NotAllowed(string part) =>
            new(ConditionNotAllowed, "'{0}' is not allowed in a condition. Use only checks, values, brackets, !, && and ||.", part);

        string SourceText(ScriptNode node)
        {
            var start = Math.Clamp(node.Span.Start.Offset, 0, expression.Length);
            var end = Math.Clamp(node.Span.End.Offset + 1, start, expression.Length);
            return expression[start..end];
        }
    }

    /// <summary>
    /// Evaluates a run condition after checking it, calling only the operands the result needs.
    /// </summary>
    /// <param name="expression">The condition text, without template braces.</param>
    /// <param name="entries">Every registered value and function.</param>
    /// <param name="toolNames">The tools of the agent running the condition.</param>
    /// <param name="values">The current value of each registered value entry.</param>
    /// <exception cref="TemplateConditionException">The condition is not usable by this agent, or one of its functions failed.</exception>
    public static async Task<bool> EvaluateConditionAsync(string expression, IReadOnlyCollection<TemplateEntry> entries,
        IEnumerable<string> toolNames, IReadOnlyDictionary<string, object?> values)
    {
        var tools = toolNames.ToArray();
        if (ValidateCondition(expression, entries, tools) is { } error)
        {
            throw new TemplateConditionException(error.Message);
        }

        // The strict context holds only the registered names: no default built-ins, no file readers,
        // and an unknown name fails instead of reading as false.
        var globals = new ScriptObject();
        foreach (var entry in entries.Where(entry => entry.Function is not null && entry.IsPermitted(tools)))
        {
            globals.Import(entry.Name, entry.Function!);
        }

        foreach (var (name, value) in values)
        {
            globals[name] = value;
        }

        var context = new TemplateContext(globals) { StrictVariables = true };
        try
        {
            return await Template.Parse(expression, lexerOptions: ConditionLexer).EvaluateAsync(context).ConfigureAwait(false) is true;
        }
        catch (ScriptRuntimeException ex) when (ex.InnerException is { } failure)
        {
            // Report the function's own reason, such as a folder outside the allowed folders, without the template position.
            throw new TemplateConditionException(failure.Message, failure);
        }
    }

    // Each argument is a literal, a flat object of text values, or a registered value of the parameter's type.
    private static bool ArgumentsFit(IReadOnlyList<ScriptExpression> arguments, ParameterInfo[] parameters,
        Dictionary<string, TemplateEntry> catalog)
    {
        var supplied = new HashSet<string>(StringComparer.Ordinal);
        var position = 0;
        foreach (var argument in arguments)
        {
            var named = argument as ScriptNamedArgument;
            var parameter = named is not null
                ? parameters.FirstOrDefault(candidate => candidate.Name == named.Name?.Name)
                : position < parameters.Length ? parameters[position++] : null;
            var value = named is not null ? named.Value : argument;
            if (parameter is null || value is null || !supplied.Add(parameter.Name!) || !Fits(value, parameter.ParameterType))
            {
                return false;
            }
        }

        return parameters.All(parameter => parameter.HasDefaultValue || supplied.Contains(parameter.Name!));

        bool Fits(ScriptExpression value, Type type) => value switch
        {
            ScriptLiteral { Value: { } literal } => type.IsInstanceOfType(literal) ||
                (TemplateEntry.TypeName(literal.GetType()) == "number" && TemplateEntry.TypeName(type) == "number"),
            ScriptObjectInitializerExpression map => type.IsAssignableFrom(typeof(ScriptObject)) &&
                map.Members.All(member => member.Value is ScriptLiteral { Value: string }),
            ScriptVariableGlobal variable => catalog.TryGetValue(variable.Name, out var entry) &&
                entry.Kind == TemplateEntry.ValueKind && entry.ResultType == TemplateEntry.TypeName(type),
            _ => false
        };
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

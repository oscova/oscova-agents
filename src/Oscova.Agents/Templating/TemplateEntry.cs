using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Oscova.Agents.Templating;

/// <summary>Describes one value or function a prompt template or a task run condition may use.</summary>
/// <param name="Name">The lower_snake_case name written in a template.</param>
/// <param name="Kind"><see cref="ValueKind"/> or <see cref="FunctionKind"/>.</param>
/// <param name="Signature">How the entry is written, such as <c>file_exists(path)</c>.</param>
/// <param name="ResultType">boolean, string, number or object.</param>
/// <param name="Description">One sentence telling what the entry returns.</param>
/// <param name="Example">A complete expression ready to insert.</param>
/// <param name="Source">The name of the plugin that registered the entry, or <see cref="BuiltInSource"/>.</param>
/// <param name="RequiredTools">Tool names an agent must already have to use the entry.</param>
public sealed record TemplateEntry(
    string Name,
    string Kind,
    string Signature,
    string ResultType,
    string Description,
    string Example,
    string Source,
    IReadOnlyList<string> RequiredTools)
{
    /// <summary>The kind of an entry that reads an available value.</summary>
    public const string ValueKind = "value";

    /// <summary>The kind of an entry that is called with arguments.</summary>
    public const string FunctionKind = "function";

    /// <summary>The result type of an entry usable as a run condition check.</summary>
    public const string BooleanType = "boolean";

    /// <summary>The source of an entry the product itself provides.</summary>
    public const string BuiltInSource = "Built-in";

    /// <summary>Gets the code behind a function entry. It never leaves the server.</summary>
    [JsonIgnore]
    public Delegate? Function { get; init; }

    /// <summary>Describes a registered function, deriving its signature and result type from its code.</summary>
    public static TemplateEntry FromFunction(string name, string description, string example, string source,
        IReadOnlyList<string> requiredTools, Delegate function)
    {
        var method = function.Method;
        var result = method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>)
            ? method.ReturnType.GetGenericArguments()[0]
            : method.ReturnType;
        var signature = $"{name}({string.Join(", ", method.GetParameters().Select(parameter => parameter.Name))})";
        return new(name, FunctionKind, signature, TypeName(result), description, example, source, requiredTools) { Function = function };
    }

    /// <summary>Writes a member of a group value, quoting a name such as <c>event-title</c> that a plain member access cannot read.</summary>
    public static string MemberPath(string group, string name) =>
        char.IsDigit(name[0]) || name.Any(c => c != '_' && !char.IsLetterOrDigit(c))
            ? group + "[" + JsonSerializer.Serialize(name) + "]"
            : group + "." + name;

    /// <summary>Returns whether an agent holding the given tools may use this entry.</summary>
    public bool IsPermitted(IEnumerable<string> toolNames) =>
        RequiredTools.All(tool => toolNames.Contains(tool, StringComparer.OrdinalIgnoreCase));

    internal static string TypeName(Type type) =>
        type == typeof(bool) ? BooleanType
        : type == typeof(string) ? "string"
        : type.IsPrimitive || type == typeof(decimal) ? "number"
        : "object";
}

using Oscova.Agents.Toolsets;

namespace Oscova.Agents.Tests.Framework.Toolsets;

/// <summary>Records what a tool saved, in place of a real output store.</summary>
internal sealed class RecordingToolOutputStore : IToolOutputStore
{
    public string? Path { get; set; } = "/mnt/tool-output-for-this-run/output.txt";
    public string? Saved { get; private set; }
    public int Calls { get; private set; }

    public string? Save(string label, string content)
    {
        Calls++;
        Saved = content;
        return Path;
    }
}

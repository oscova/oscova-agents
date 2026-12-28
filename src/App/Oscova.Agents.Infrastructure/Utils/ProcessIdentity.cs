using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Oscova.Agents.Infrastructure.Utils;

/// <summary>Identifies one native process lifetime across independent readers.</summary>
public static class ProcessIdentity
{
    /// <summary>Returns the native process creation marker for cross-process identity checks.</summary>
    public static long GetStartIdentifier(Process process)
    {
        if (!OperatingSystem.IsLinux()) { return process.StartTime.ToUniversalTime().Ticks; }

        // Linux start-time timestamps drift between readers, kernel start ticks identify the same process.
        var stat = File.ReadAllText($"/proc/{process.Id}/stat");
        var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return long.Parse(fields[19], CultureInfo.InvariantCulture);
    }

    /// <summary>Returns a recorded process while it runs, or null once it ended or its number belongs to another program.</summary>
    public static Process? FindRecorded(int processId, Func<Process, bool> isRecorded)
    {
        Process? process = null;
        try
        {
            process = Process.GetProcessById(processId);
            if (Matches(process, isRecorded))
            {
                // An open handle keeps the number from being reused while the caller works with the process.
                if (OperatingSystem.IsWindows()) { _ = process.SafeHandle; }

                if (!process.HasExited) { return process; }
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException) { /* It ended meanwhile. */ }
        catch
        {
            process?.Dispose();
            throw;
        }

        process?.Dispose();
        return null;
    }

    private static bool Matches(Process process, Func<Process, bool> isRecorded)
    {
        try { return isRecorded(process); }
        // The system hides the start time only for processes of other accounts, and Oscova never records those.
        catch (Win32Exception) { return false; }
    }
}

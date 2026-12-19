using System.Text;
using Microsoft.Mxc.Sdk.V1;
using Oscova.Agents.Execution;
using Oscova.Agents.Toolsets;

namespace Oscova.Agents.Plugins.Mxc;

/// <summary>Drains an independent native process before completing the host's background-job ownership.</summary>
internal sealed class MxcBackgroundJob : IExecutionBackgroundJob
{
    private readonly MxcProcess _process;
    private readonly Stream _input;
    private readonly Task _output;
    private readonly Task _error;
    private readonly Lock _gate = new();
    private Task? _stop;
    public Task Completion { get; }
    public bool HasExited => Completion.IsCompleted;
    public int? ExitCode { get; private set; }

    public MxcBackgroundJob(MxcProcess process, BoundedOutputBuffer buffer)
    {
        _process = process;
        _input = process.StandardInput ?? throw new IOException("MXC did not provide command input.");
        _output = DrainAsync(process.StandardOutput, buffer);
        _error = DrainAsync(process.StandardError, buffer);
        Completion = CompleteAsync();
    }

    public async Task StartAsync(string command, ExecutionCommandInput? input, CancellationToken ct)
    {
        var script = OperatingSystem.IsWindows()
            ? FrameWindowsInput(input) + ". ([ScriptBlock]::Create(" + Decode(input?.StandardInput is null ? command : "$__oscovaInput | " + command) +
              ")); if ($?) { exit $LASTEXITCODE } else { exit 1 }\n"
            : FramePosixInput(command, input) + "\nexit $?\n";
        await _input.WriteAsync(Encoding.UTF8.GetBytes(script), ct).ConfigureAwait(false);
        await _input.FlushAsync(ct).ConfigureAwait(false);
        _input.Dispose();
    }

    // The shell reads its script from stdin, so caller input and environment are framed inside the script.
    private static string FramePosixInput(string command, ExecutionCommandInput? input)
    {
        var exports = string.Concat((input?.Environment ?? new Dictionary<string, string>())
            .Select(entry => $"export {entry.Key}='{entry.Value.Replace("'", "'\\''", StringComparison.Ordinal)}'\n"));
        if (input?.StandardInput is not { } stdin) { return exports + command; }

        var tag = "OSCOVA_STDIN_" + Guid.NewGuid().ToString("N");
        return $"{exports}{{ {command}\n}} <<'{tag}'\n{stdin}\n{tag}";
    }

    // shortcut: Windows input reaches only the command's first pipeline element, which covers single-command hooks.
    private static string FrameWindowsInput(ExecutionCommandInput? input)
    {
        var exports = string.Concat((input?.Environment ?? new Dictionary<string, string>())
            .Select(entry => $"$env:{entry.Key} = {Decode(entry.Value)}\n"));
        return input?.StandardInput is { } stdin ? exports + "$__oscovaInput = " + Decode(stdin) + "\n" : exports;
    }

    private static string Decode(string value) =>
        "[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)) + "'))";

    private static Task DrainAsync(Stream? stream, BoundedOutputBuffer buffer) => Task.Run(async () =>
    {
        if (stream is null) { return; }

        using (stream)
        {
            var bytes = new byte[4096];
            int count;
            while ((count = await stream.ReadAsync(bytes).ConfigureAwait(false)) > 0) { buffer.Append(bytes.AsSpan(0, count)); }
        }
    });

    private async Task CompleteAsync()
    {
        try
        {
            var result = await _process.WaitAsync().ConfigureAwait(false);
            ExitCode = result.ExitCode;
        }
        finally
        {
            try
            {
                // End descendants before draining, while keeping caller-owned streams open.
                _process.Kill();
                await Task.WhenAll(_output, _error).ConfigureAwait(false);
            }
            finally { _process.Dispose(); }
        }
    }

    public Task RefreshAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.CompletedTask; }

    public Task StopAsync(CancellationToken ct)
    {
        lock (_gate) { return _stop ??= StopCoreAsync(); }
    }

    private async Task StopCoreAsync()
    {
        if (!Completion.IsCompleted)
        {
            try { _process.Kill(); }
            // Completion owns disposal and may be finishing its finally block concurrently.
            catch (ObjectDisposedException) { }
        }

        await Completion.ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => new(StopAsync(CancellationToken.None));
}

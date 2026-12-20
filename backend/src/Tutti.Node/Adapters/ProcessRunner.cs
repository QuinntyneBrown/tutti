using System.Collections;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>
/// The real <see cref="IProcessRunner"/> (ADR-0002). Arguments go through <see cref="ProcessStartInfo.ArgumentList"/>,
/// so no shell ever parses them (L2-028 AC4). On timeout or cancellation it asks the process to stop
/// (SIGTERM on Unix), then stops the whole tree after a grace period (L2-027, L2-030 AC3).
/// </summary>
public sealed partial class ProcessRunner(TimeProvider time, ILogger<ProcessRunner> logger) : IProcessRunner
{
    public static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How a child starts: directly (no shell), as the node's own user — no <c>UserName</c>, no elevation
    /// <c>Verb</c> such as <c>runas</c> (L2-049 AC3) — with the arguments as a list (L2-028 AC4).
    /// </summary>
    public static ProcessStartInfo StartInfo(ProcessSpec spec)
    {
        var info = new ProcessStartInfo(spec.FileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            WorkingDirectory = spec.WorkingDirectory ?? Environment.CurrentDirectory,
        };
        foreach (var a in spec.Arguments) info.ArgumentList.Add(a);
        if (spec.Environment is not null)
            foreach (var (k, v) in spec.Environment)
                if (v is null) info.Environment.Remove(k); else info.Environment[k] = v;
        return info;
    }

    public async Task<ProcessResult> RunAsync(ProcessSpec spec, Func<string, ValueTask>? onOutput, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check($"a child process ({Path.GetFileName(spec.FileName)})");
        var info = StartInfo(spec);

        using var process = new Process { StartInfo = info };
        try
        {
            if (!process.Start()) return new ProcessResult(-1, false, "The process did not start.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return new ProcessResult(-1, false, ex.Message);
        }
        process.StandardInput.Close();

        var gate = new SemaphoreSlim(1, 1);
        async Task Pump(StreamReader reader)
        {
            while (await reader.ReadLineAsync(CancellationToken.None) is { } line)
            {
                if (onOutput is null) continue;
                await gate.WaitAsync(CancellationToken.None);
                try { await onOutput(line); } finally { gate.Release(); }
            }
        }
        var pumps = Task.WhenAll(Pump(process.StandardOutput), Pump(process.StandardError));

        using var timeout = new CancellationTokenSource(spec.Timeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            await process.WaitForExitAsync(linked.Token);
        }
        catch (OperationCanceledException)
        {
            await StopAsync(process);
            await pumps.WaitAsync(TimeSpan.FromSeconds(2), time, CancellationToken.None).ContinueWith(_ => { });
            return new ProcessResult(process.HasExited ? process.ExitCode : -1, TimedOut: timeout.IsCancellationRequested);
        }
        await pumps;
        return new ProcessResult(process.ExitCode, false);
    }

    private async Task StopAsync(Process process)
    {
        try
        {
            if (!OperatingSystem.IsWindows() && !process.HasExited)
            {
                _ = Kill(process.Id, 15); // SIGTERM: let the agent stop cleanly
                using var grace = new CancellationTokenSource(StopGrace, time);
                try { await process.WaitForExitAsync(grace.Token); } catch (OperationCanceledException) { }
            }
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10), time);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            logger.LogWarning(ex, "Could not stop process {Pid}", SafeId(process));
        }
    }

    private static int SafeId(Process p) { try { return p.Id; } catch { return -1; } }

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Kill(int pid, int signal);
}

/// <summary>The real environment of the node process.</summary>
public sealed class SystemEnvironment : IProcessEnvironment
{
    public string? Get(string name) => Environment.GetEnvironmentVariable(name);

    public IReadOnlyDictionary<string, string> All() =>
        Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string?)e.Value ?? "", OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
}

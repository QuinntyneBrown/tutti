using System.Collections;
using System.Diagnostics;
using System.Text;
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
            StandardInputEncoding = spec.StandardInput is null ? null : new UTF8Encoding(false),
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
        using var scope = spec.Scope is { } owner ? new ProcessScope(owner, time, logger) : null;
        scope?.Mark(info);

        using var process = new Process { StartInfo = info };
        try
        {
            if (!process.Start()) return new ProcessResult(-1, false, "The process did not start.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return new ProcessResult(-1, false, ex.Message);
        }

        scope?.Add(process);
        if (spec.OnStarted is { } started)
            try { started(process.Id, process.StartTime); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { } // it has already ended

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
        using var timeout = spec.Timeout is { } limit ? new CancellationTokenSource(limit, time) : null;
        using var linked = timeout is not null
            ? CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Drain stdout and stderr before writing. Either pipe can fill while the other end
        // is waiting, and no input operation should prevent timeout or cancellation.
        var output = Task.WhenAll(Pump(process.StandardOutput), Pump(process.StandardError));
        var input = SupplyInputAsync(process, spec.StandardInput, linked.Token);
        var pumps = Task.WhenAll(output, input);
        try
        {
            await process.WaitForExitAsync(linked.Token);
            // L2-353: before the rest of the output, which a leftover can hold open.
            if (scope is not null) await scope.StopAsync();
            await pumps.WaitAsync(linked.Token);
        }
        catch (OperationCanceledException)
        {
            await StopAsync(process);
            if (scope is not null) await scope.StopAsync();
            await pumps.WaitAsync(TimeSpan.FromSeconds(2), time, CancellationToken.None).ContinueWith(_ => { });
            return new ProcessResult(process.HasExited ? process.ExitCode : -1, TimedOut: timeout?.IsCancellationRequested == true);
        }
        if (!await input && process.ExitCode == 0)
        {
            logger.LogWarning("The child closed standard input before the prompt was delivered");
            return new ProcessResult(-1, false);
        }
        return new ProcessResult(process.ExitCode, false);
    }

    public async Task<bool> StopLeftoverAsync(int processId, DateTimeOffset startedAt)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            if ((process.StartTime - startedAt.LocalDateTime).Duration() > TimeSpan.FromSeconds(1)) return true;
            logger.LogWarning("Stopping process {Pid}, which an earlier run of this node left behind", processId);
            await StopAsync(process);
            return process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return true; } // it is gone
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    public Task StopLeftoversAsync(Guid scope) => ProcessScope.StopMarkedAsync(scope, time, logger);

    private static async Task<bool> SupplyInputAsync(Process process, string? text, CancellationToken token)
    {
        try
        {
            using var writer = process.StandardInput;
            if (text != null)
                await writer.BaseStream.WriteAsync(Encoding.UTF8.GetBytes(text), token);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
        {
            return false;
        }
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
    public bool IsWindows => OperatingSystem.IsWindows();

    public bool IsMacOS => OperatingSystem.IsMacOS();

    public bool HasDesktop => Environment.UserInteractive;

    public string? Get(string name) => Environment.GetEnvironmentVariable(name);

    public IReadOnlyDictionary<string, string> All() =>
        Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string?)e.Value ?? "", OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
}

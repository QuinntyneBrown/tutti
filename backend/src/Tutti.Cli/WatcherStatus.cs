using System.Diagnostics;

namespace Tutti.Cli;

// L2-321. A one-shot watcher normally has no process between checks.
internal static class WatcherStatus
{
    private const string WindowsQuery = """
        $ErrorActionPreference = 'Stop'
        $task = Get-ScheduledTask -TaskName 'Tutti Source Watch' -TaskPath '\'
        $info = $task | Get-ScheduledTaskInfo
        "state = $($task.State)"
        if ($info.LastRunTime.Year -gt 2000) { "last exit code = $($info.LastTaskResult)" }
        if ($info.NextRunTime) { "next check = $($info.NextRunTime.ToString('s'))" }
        """;

    public static async Task<int> RunAsync(CliContext context)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            string report;
            if (OperatingSystem.IsMacOS())
            {
                var uid = await Read(deadline.Token, "/usr/bin/id", "-u");
                report = await Read(deadline.Token, "launchctl", "print", $"gui/{uid}/to.tutti.source-watch");
            }
            else if (OperatingSystem.IsWindows())
            {
                var shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                report = await Read(deadline.Token, shell, "-NoProfile", "-NonInteractive", "-Command", WindowsQuery);
            }
            else
            {
                await Read(deadline.Token, "systemctl", "--user", "is-active", "tutti-source-watch.timer");
                report = await Read(deadline.Token, "systemctl", "--user", "show", "tutti-source-watch.service",
                    "--property=ActiveState,ExecMainStatus,ExecMainStartTimestamp");
            }

            // launchctl includes nested resource groups with their own state. Read the first match.
            var lines = report.Split('\n', StringSplitOptions.TrimEntries);
            string? Field(string prefix) => lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
            var state = Field("state = ") ?? Field("ActiveState=");
            var code = Field("last exit code = ") ?? Field("ExecMainStatus=");
            var interval = Field("run interval = ");
            var next = Field("next check = ");
            var schedule = next != null ? $" Next check {next}." : interval != null ? $" Checks every {interval}." : "";
            var (message, exit) = state switch
            {
                "running" or "Running" or "activating" => ("Checking now.", 0),
                "Disabled" => ("Disabled.", 1),
                "Ready" when next == null => ("No next check scheduled.", 1),
                "inactive" when string.IsNullOrEmpty(Field("ExecMainStartTimestamp=")) => ("Waiting for first check.", 1),
                "not running" or "Ready" or "inactive" or "failed" => code switch
                {
                    "0" when state != "failed" => ("Healthy. Scheduled and idle. Last check succeeded.", 0),
                    null when Field("runs = ") is null or "0" => ("Waiting for first check.", 1),
                    null => ("Last check could not be verified.", 1),
                    _ => ($"Last check failed (exit {code}).", 1)
                },
                _ => ("Unable to verify the schedule.", 1)
            };
            await context.Out.WriteLineAsync($"Version watcher — {message}{schedule}");
            return exit;
        }
        catch (OperationCanceledException)
        {
            if (context.Cancel.IsCancellationRequested) return 130;
            await context.Error.WriteLineAsync("Version watcher — scheduler query timed out.");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            await context.Error.WriteLineAsync($"Version watcher — not scheduled or inaccessible. {ex.Message}");
            return 1;
        }
    }

    private static async Task<string> Read(CancellationToken token, string command, params string[] args)
    {
        var start = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException($"Cannot run {command}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw;
        }
        if (process.ExitCode != 0) throw new IOException((await error).Trim());
        return (await output).Trim();
    }
}

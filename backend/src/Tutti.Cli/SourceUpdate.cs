using System.Diagnostics;

namespace Tutti.Cli;

// L2-320: one scheduler tick. Never depend on the node that the installer will stop.
internal static class SourceUpdate
{
    public static async Task<int> CheckAsync(CliContext context, bool force)
    {
        try
        {
            if (!Directory.Exists(".git")) throw new IOException("Run update-check at the root of the Tutti clone.");
            using var lease = File.Open(".git/tutti-update.lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            const string marker = ".git/tutti-deployed";
            var cancel = context.Cancel;
            Task<string> Git(params string[] args) => Run("git", args, cancel);
            async Task<bool> CleanMain() =>
                await Git("branch", "--show-current") == "main" &&
                await Git("status", "--porcelain", "--untracked-files=normal") == "";

            await Git("fetch", "--quiet", "--no-tags", "origin", "refs/heads/main:refs/remotes/origin/main");
            var tip = await Git("rev-parse", "refs/remotes/origin/main");
            var head = await Git("rev-parse", "HEAD");
            if (!force && head == tip && File.Exists(marker) && File.ReadAllText(marker).Trim() == tip)
            {
                await context.Out.WriteLineAsync($"Already deployed {tip}. Use tutti update-check --force to rebuild and restart.");
                return 0;
            }
            if (!await CleanMain()) throw new IOException("Update deferred. Expected a clean main branch.");
            if (head != tip)
            {
                await Git("merge-base", "--is-ancestor", head, tip);
                await Git("merge", "--ff-only", "--no-overwrite-ignore", tip);
            }
            if (await Git("rev-parse", "HEAD") != tip || !await CleanMain())
                throw new IOException("Checkout changed during update. Deployment deferred.");

            await context.Out.WriteLineAsync($"Deploying {tip} with a forced restart.");
            bool windows = OperatingSystem.IsWindows();
            List<string> args = windows
                ? ["-NoProfile", "-NonInteractive", "-File", "installer/windows/install.ps1", "-Force"]
                : [OperatingSystem.IsMacOS() ? "scripts/deploy-local" : "installer/linux/install.sh", "--force"];
            if (context.Environment("TUTTI_WATCH_HOST") is { Length: > 0 } host)
            {
                if (host == "-") args.Add(windows ? "-NoHttps" : "--no-https");
                else args.AddRange([windows ? "-HostName" : "--host", host]);
            }
            if (context.Environment("TUTTI_WATCH_PORT") is { Length: > 0 } port)
                args.AddRange([windows ? "-Port" : "--port", port]);
            await Run(windows ? context.Environment("TUTTI_WATCH_SHELL") ?? "powershell.exe" : "bash", args, cancel, deploy: true);
            File.WriteAllText(marker, tip);
            return 0;
        }
        catch (OperationCanceledException) { return 130; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            await context.Error.WriteLineAsync($"update-check: {ex.Message}");
            return 1;
        }
    }

    private static async Task<string> Run(string file, IEnumerable<string> args, CancellationToken cancel, bool deploy = false)
    {
        var start = new ProcessStartInfo(file) { RedirectStandardOutput = !deploy };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        start.Environment["GCM_INTERACTIVE"] = "Never";
        start.Environment["TUTTI_NO_DEPLOY"] = "1"; // avoid a duplicate deployment from post-merge
        if (deploy) start.Environment["TUTTI_WATCH_DEPLOY"] = "1";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        if (!deploy) timeout.CancelAfter(TimeSpan.FromMinutes(2));
        using var process = Process.Start(start) ?? throw new IOException($"Cannot start {file}.");
        var output = deploy ? Task.FromResult("") : process.StandardOutput.ReadToEndAsync();
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            if (!cancel.IsCancellationRequested) throw new IOException($"{file} timed out.");
            throw;
        }
        if (process.ExitCode != 0) throw new IOException($"{file} {args.First()} exited with {process.ExitCode}.");
        return (await output).Trim();
    }
}

using Tutti.Node.Health;
using Tutti.Node.Seams;

namespace Tutti.Node.Updates;

// L2-322. Only Settings requests this snapshot. Never run a fetch on the regular node poll.
internal static class SourceUpdateStatus
{
    public static async Task<IResult> ReadAsync(IProcessRunner processes, IProcessEnvironment environment, CancellationToken ct)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var root = environment.IsWindows ? @"C:\projects\tutti" : Path.Combine(home, "projects", "tutti");
        // The service may have no DOTNET_ROOT for a global tool. Installers publish a self-contained CLI here.
        var cli = Path.Combine(AppContext.BaseDirectory, environment.IsWindows ? "tutti.exe" : "tutti");
        var limit = TimeSpan.FromSeconds(12);
        var watcher = Watcher();
        var updates = Compare();
        return Results.Ok(new { watcher = await watcher, updates = await updates });

        async Task<string> Watcher()
        {
            string? report = null;
            var result = await processes.RunAsync(new ProcessSpec(cli, ["update-status"], null, limit), line =>
            {
                // @remove-when windows support drops legacy non-UTF-8 console code pages for redirected CLI stdout.
                // Windows code pages can replace the legacy em dash when stdout is redirected.
                const string prefix = "Version watcher - ";
                if (line.StartsWith(prefix, StringComparison.Ordinal) ||
                    line.StartsWith("Version watcher — ", StringComparison.Ordinal))
                    report = line[prefix.Length..];
                return ValueTask.CompletedTask;
            }, ct);
            // Both streams can contain diagnostics. Return only known labels to the browser.
            if (result.TimedOut || !result.Started || report is null) return "Unavailable";
            foreach (var label in new[] { "Healthy", "Checking now", "Disabled", "Waiting for first check",
                         "Last check failed", "No next check scheduled" })
                if (report.StartsWith(label, StringComparison.Ordinal)) return label;
            return "Unavailable";
        }

        async Task<string> Compare()
        {
            ProcessSpec Git(params string[] args) => new("git", args, root, limit,
                new Dictionary<string, string?> { ["GIT_TERMINAL_PROMPT"] = "0", ["GCM_INTERACTIVE"] = "Never" });
            var fetch = Git("fetch", "--quiet", "--no-tags", "--no-write-fetch-head", "origin",
                "refs/heads/main:refs/remotes/origin/main");
            if (await processes.RunAsync(fetch, null, ct) is not { ExitCode: 0, TimedOut: false, Started: true })
                return "Unknown";
            string? value = null;
            var read = await processes.RunAsync(Git("show", "refs/remotes/origin/main:VERSION"), line =>
            {
                value = value is null ? line.Trim() : "";
                return ValueTask.CompletedTask;
            }, ct);
            if (read is not { ExitCode: 0, TimedOut: false, Started: true } ||
                !Version.TryParse(value, out var latest) || latest.Build < 0 || latest.Revision >= 0 ||
                !Version.TryParse(HealthReport.Version, out var running)) return "Unknown";
            return latest == running ? "Up to date" : latest > running ? $"Update available · {latest}" : "Ahead of main";
        }
    }
}

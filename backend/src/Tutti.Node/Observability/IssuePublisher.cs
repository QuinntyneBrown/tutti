using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Observability;

/// <summary>
/// Publishes newly filed issue reports to <c>origin/main</c> from an isolated temporary Git worktree (L2-345).
/// Unrelated working-tree edits and staged files are never touched, and <c>--no-verify</c> skips hooks so filing
/// a report never bumps <c>VERSION</c> or triggers a local redeploy loop.
/// </summary>
public sealed class IssuePublisher(
    IAppDataPaths paths,
    IConfiguration configuration,
    IProcessRunner processes,
    ILogger<IssuePublisher> logger)
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(60);
    private static readonly IReadOnlyDictionary<string, string?> GitEnvironment = new Dictionary<string, string?>
    {
        ["GIT_TERMINAL_PROMPT"] = "0",
        ["GCM_INTERACTIVE"] = "never",
    };

    public bool Enabled => !string.Equals(configuration["Tutti:Issues:AutoPublish"], "false", StringComparison.OrdinalIgnoreCase);

    public bool CanPublish(string directory) => Enabled && FindGitRoot(directory) is not null;

    internal static string? FindGitRoot(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return null;
        string? current;
        try { current = Path.GetFullPath(directory); }
        catch (Exception) { return null; }

        while (!string.IsNullOrEmpty(current))
        {
            var marker = Path.Combine(current, ".git");
            if (Directory.Exists(marker) || File.Exists(marker)) return current;
            current = Path.GetDirectoryName(current);
        }
        return null;
    }

    public async Task<bool> PublishAsync(
        string directory,
        string reportName,
        string title,
        string markdown,
        Guid? jobId,
        Action<string, string, string>? onRenumber,
        CancellationToken cancellationToken)
    {
        if (!Enabled) return false;
        var repoRoot = FindGitRoot(directory);
        if (repoRoot is null) return false;

        var fullDir = Path.GetFullPath(directory);
        var relDir = Path.GetRelativePath(repoRoot, fullDir);
        if (relDir.StartsWith("..", StringComparison.Ordinal)) return false;

        var singleLineTitle = SanitizeTitle(title);
        var worktreeRoot = Path.Combine(paths.DataDirectory, "issues-publish");
        Directory.CreateDirectory(worktreeRoot);

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fetch = await RunGitAsync(repoRoot, ["fetch", "origin", "main"], cancellationToken);
            if (!fetch.Ok)
            {
                logger.LogWarning("Could not fetch origin/main to publish issue {Report}: {Error}", reportName, fetch.Output);
                return false;
            }

            var worktree = Path.Combine(worktreeRoot, Guid.NewGuid().ToString("N"));
            var addWorktree = await RunGitAsync(repoRoot, ["worktree", "add", "--detach", worktree, "origin/main"], cancellationToken);
            if (!addWorktree.Ok)
            {
                logger.LogWarning("Could not create temporary worktree for issue {Report}: {Error}", reportName, addWorktree.Output);
                return false;
            }

            try
            {
                var wtIssuesDir = relDir == "." ? worktree : Path.Combine(worktree, relDir);
                Directory.CreateDirectory(wtIssuesDir);

                // Check for duplicate job report already on origin/main and allocate next free number.
                var dash = reportName.IndexOf('-');
                var originalNum = dash >= 3 && int.TryParse(reportName.AsSpan(0, dash), out var parsed) ? parsed : 1;
                var suffix = dash >= 0 ? reportName[dash..] : "-owner-report.md";
                var maxOnOrigin = 0;
                foreach (var path in Directory.EnumerateFiles(wtIssuesDir, "*.md"))
                {
                    var name = Path.GetFileName(path);
                    if (jobId is { } id && name.EndsWith($"-job-{id:N}.md", StringComparison.Ordinal))
                    {
                        logger.LogInformation("Issue for job {JobId} is already on origin/main as {Name}", id, name);
                        return true;
                    }
                    var existingDash = name.IndexOf('-');
                    if (existingDash >= 3 && int.TryParse(name.AsSpan(0, existingDash), out var n))
                        maxOnOrigin = Math.Max(maxOnOrigin, n);
                }

                var targetNum = originalNum <= maxOnOrigin ? checked(maxOnOrigin + 1) : originalNum;
                var targetNumText = targetNum.ToString("D3");
                var targetName = targetNumText + suffix;
                var originalNumText = originalNum.ToString("D3");
                var content = targetName == reportName
                    ? markdown
                    : RewriteHeading(markdown, originalNumText, targetNumText);

                var targetPath = Path.Combine(wtIssuesDir, targetName);
                await File.WriteAllTextAsync(targetPath, content, cancellationToken);

                var relGitPath = (relDir == "." ? targetName : Path.Combine(relDir, targetName)).Replace('\\', '/');
                var stage = await RunGitAsync(worktree, ["add", "--", relGitPath], cancellationToken);
                if (!stage.Ok)
                {
                    logger.LogWarning("Could not stage issue {Report}: {Error}", targetName, stage.Output);
                    return false;
                }

                var commitArgs = await BuildCommitArgsAsync(worktree, $"{targetNumText}: {singleLineTitle}", relGitPath, cancellationToken);
                var commit = await RunGitAsync(worktree, commitArgs, cancellationToken);
                if (!commit.Ok)
                {
                    logger.LogWarning("Could not commit issue {Report}: {Error}", targetName, commit.Output);
                    return false;
                }

                var push = await RunGitAsync(worktree, ["push", "origin", "HEAD:refs/heads/main"], cancellationToken);
                if (push.Ok)
                {
                    if (targetName != reportName)
                        onRenumber?.Invoke(reportName, targetName, content);
                    logger.LogInformation("Published issue {Report} to origin/main", targetName);
                    return true;
                }

                logger.LogWarning("Push attempt {Attempt}/{Max} for issue {Report} failed: {Error}",
                    attempt, MaxAttempts, targetName, push.Output);
            }
            finally
            {
                await RemoveWorktreeAsync(repoRoot, worktree);
            }
        }
        return false;
    }

    private async Task<string[]> BuildCommitArgsAsync(string worktree, string message, string relGitPath, CancellationToken ct)
    {
        var args = new List<string>();
        var userName = await RunGitAsync(worktree, ["config", "user.name"], ct);
        if (!userName.Ok || string.IsNullOrWhiteSpace(userName.Output))
        {
            args.Add("-c");
            args.Add("user.name=Tutti");
        }
        var userEmail = await RunGitAsync(worktree, ["config", "user.email"], ct);
        if (!userEmail.Ok || string.IsNullOrWhiteSpace(userEmail.Output))
        {
            args.Add("-c");
            args.Add("user.email=tutti@local");
        }
        args.AddRange(["commit", "--no-verify", "-m", message, "--", relGitPath]);
        return [.. args];
    }

    private async Task RemoveWorktreeAsync(string repoRoot, string worktree)
    {
        try
        {
            await RunGitAsync(repoRoot, ["worktree", "remove", "--force", worktree], CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not cleanly remove temporary worktree {Worktree}", worktree);
        }
        try
        {
            if (Directory.Exists(worktree))
                Workspaces.WorkspaceProvider.ForceDelete(worktree);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not delete temporary worktree folder {Worktree}", worktree);
        }
        try
        {
            await RunGitAsync(repoRoot, ["worktree", "prune"], CancellationToken.None);
        }
        catch (Exception) { }
    }

    private async Task<(bool Ok, string Output)> RunGitAsync(string cwd, IReadOnlyList<string> args, CancellationToken ct)
    {
        var lines = new List<string>();
        var result = await processes.RunAsync(
            new ProcessSpec("git", args, cwd, GitTimeout, GitEnvironment),
            line =>
            {
                lines.Add(line);
                return ValueTask.CompletedTask;
            },
            ct);
        var ok = result.Started && !result.TimedOut && result.ExitCode == 0;
        var output = string.Join('\n', lines).Trim();
        if (!ok && string.IsNullOrEmpty(output))
            output = result.TimedOut ? "git timed out" : result.StartError ?? $"exit code {result.ExitCode}";
        return (ok, output);
    }

    private static string RewriteHeading(string markdown, string oldNumber, string newNumber)
    {
        var prefix = $"# {oldNumber} — ";
        return markdown.StartsWith(prefix, StringComparison.Ordinal)
            ? $"# {newNumber} — " + markdown[prefix.Length..]
            : markdown;
    }

    private static string SanitizeTitle(string title)
    {
        var clean = new string(title.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return clean.Length == 0 ? "Filed issue" : clean.Length > 160 ? clean[..160] : clean;
    }
}

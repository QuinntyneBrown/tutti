using System.Text.RegularExpressions;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Workspaces;

/// <summary>
/// Job folders under <c>&lt;data&gt;/workspaces/&lt;jobId&gt;</c> (L2-029). Each is created empty, readable only by
/// the user on Unix, and every path is checked to stay under the workspaces root (AC3).
/// </summary>
public sealed class WorkspaceProvider(IAppDataPaths paths) : IWorkspaceProvider
{
    public string Root => Path.Combine(paths.DataDirectory, "workspaces");

    public string PathFor(Guid jobId)
    {
        var root = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(root, jobId.ToString("N")));
        if (!path.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidOperationException("Workspace path escapes the workspaces folder.");
        return path;
    }

    public string? Find(Guid jobId) => PathFor(jobId) is var path && Directory.Exists(path) ? path : null;

    public Task<string> CreateAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = PathFor(jobId);
        // Preserve the entire checkout, including unpushed commits. A failed rename must
        // leave the old folder in place and fail preparation instead of falling back to deletion.
        if (Directory.Exists(path)) Directory.Move(path, $"{path}.attempt-{Guid.NewGuid():N}");
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return Task.FromResult(path);
    }

    public Task DeleteAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = PathFor(jobId);
        if (Directory.Exists(path)) ForceDelete(path);
        foreach (var beside in Worker.JobInputs.Beside(path).ToArray()) ForceDelete(beside);
        File.Delete(path + ".json"); // CheckoutRecord
        if (Directory.Exists(Root))
            foreach (var saved in Directory.EnumerateDirectories(Root, $"{jobId:N}.attempt-*"))
                if (WorkspaceId(saved) == jobId) ForceDelete(saved);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>(!Directory.Exists(Root) ? [] : Directory.EnumerateDirectories(Root)
            .Select(WorkspaceId).Where(id => id != Guid.Empty).Distinct().ToList());

    private static Guid WorkspaceId(string path)
    {
        var parts = Path.GetFileName(path).Split(".attempt-", StringSplitOptions.None);
        if (parts.Length > 2 || (parts.Length == 2 && !Guid.TryParseExact(parts[1], "N", out _))) return Guid.Empty;
        return Guid.TryParseExact(parts[0], "N", out var id) ? id : Guid.Empty;
    }

    /// <summary>Deletes a folder even when git left read-only files in it (Windows).</summary>
    public static void ForceDelete(string path)
    {
        if (!OperatingSystem.IsWindows()) // Input folders are read-only too (L2-287).
            foreach (var folder in Directory.EnumerateDirectories(path, "*", new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = FileAttributes.ReparsePoint }).Prepend(path))
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        foreach (var file in Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(path, recursive: true);
    }
}

/// <summary>The real free-space reader.</summary>
public sealed class DriveDiskSpace : IDiskSpace
{
    public long FreeBytes(string path)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path));
        return string.IsNullOrEmpty(root) ? long.MaxValue : new DriveInfo(root).AvailableFreeSpace;
    }
}

/// <summary>A prepared workspace, or why it could not be prepared. <see cref="BaseCommit"/> is the checked-out commit.</summary>
public sealed record PreparedWorkspace(string? Path, string? Error, string? BaseCommit = null)
{
    public bool Succeeded => Error is null;

    public CheckoutRecord? Record { get; init; }
    /// <summary>For a checkout that an earlier attempt worked in: what it left there (L2-274). Null for a clean one.</summary>
    public string? Kept { get; init; }
}

/// <summary>Creates a job's workspace and checks out its repository with the user's own git (L2-029).</summary>
public sealed partial class JobWorkspaces(IWorkspaceProvider provider, IProcessRunner processes)
{
    public static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(10);
    public const string CheckoutFailed = "Repository checkout failed: ";

    private bool Publication { get; init; }

    // ProcessRunner overlays these keys on the inherited environment. Omitting GCM_INTERACTIVE
    // preserves both the Windows desktop helper default and an explicit user opt-out (L2-031 AC6).
    public JobWorkspaces ForPublication(bool windows) => new(provider, processes)
    {
        Publication = true,
        GitEnvironment = windows
            ? new Dictionary<string, string?> { ["GIT_TERMINAL_PROMPT"] = "0" }
            : GitEnvironment,
    };

    internal IReadOnlyDictionary<string, string?> GitEnvironment { get; private init; } = new Dictionary<string, string?>
    {
        ["GIT_TERMINAL_PROMPT"] = "0",
        ["GCM_INTERACTIVE"] = "never",
    };

    [GeneratedRegex("^[0-9a-fA-F]{40}$")]
    private static partial Regex CommitSha();

    /// <param name="self">This computer, so that a job it ran before can go on in the same checkout (L2-274).</param>
    public async Task<PreparedWorkspace> PrepareAsync(JobState job, CancellationToken cancellationToken, Guid? self = null)
    {
        if (self is not null && job.PreviousRun?.Node == self && await ContinueAsync(job, cancellationToken) is { } kept) return kept;
        var path = await provider.CreateAsync(job.JobId, cancellationToken);
        File.Delete(RecordPath(path)); // the record of a checkout that was set aside
        if (job.Draft.Repository is not { } repo) return Remember(new PreparedWorkspace(path, null), null);

        PreparedWorkspace Remember(PreparedWorkspace workspace, string? branch)
        {
            var record = new CheckoutRecord(job.Draft.Repository?.Url, job.Draft.Repository?.Ref, workspace.BaseCommit, branch);
            WriteRecord(path, record);
            return workspace with { Record = record };
        }

        string[][] steps = repo.Ref is { } r && CommitSha().IsMatch(r)
            ?
            [
                ["init", "--quiet"],
                ["remote", "add", "origin", repo.Url],
                ["fetch", "--depth", "1", "origin", r],
                ["checkout", "--quiet", "--detach", "FETCH_HEAD"],
            ]
            : [["clone", "--depth", "1", "--no-tags", .. repo.Ref is { } branch ? new[] { "--branch", branch } : [], "--", repo.Url, path]];

        foreach (var args in steps)
        {
            var error = await GitAsync(args, steps.Length == 1 ? null : path, cancellationToken,
                Publication ? $"git {args[0]} failed." : null);
            if (error is not null) return new PreparedWorkspace(path, CheckoutFailed + error);
        }
        return Remember(new PreparedWorkspace(path, null, await HeadAsync(path, cancellationToken)), await CurrentBranchAsync(path, cancellationToken));
    }

    /// <summary>The workspace's HEAD commit, or null when it has none.</summary>
    public async Task<string?> HeadAsync(string path, CancellationToken cancellationToken)
    {
        var (error, lines) = await GitWithOutputAsync(["rev-parse", "HEAD"], path, cancellationToken);
        var sha = lines.LastOrDefault()?.Trim();
        return error is null && sha is not null && CommitSha().IsMatch(sha) ? sha.ToLowerInvariant() : null;
    }

    /// <summary>
    /// Compares a review-only checkout with its starting commit and checks whether the remote target branch gained
    /// a commit that exists locally in this checkout (L2-338 AC3, AC4). Never modifies or undoes remote refs.
    /// </summary>
    public async Task<ReviewViolation?> CheckReviewCleanAsync(string path, string baseCommit, string? branch, CancellationToken ct)
    {
        var (statusErr, statusLines) = await GitWithOutputAsync(["status", "--porcelain", "--untracked-files=normal"], path, ct);
        var changed = statusErr is null
            ? statusLines.Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => l.Length > 3 ? l[3..].Trim() : l.Trim())
                .Distinct(StringComparer.Ordinal).ToArray()
            : [];

        var (revErr, revLines) = await GitWithOutputAsync(["rev-list", $"{baseCommit}..HEAD"], path, ct);
        var commits = revErr is null
            ? revLines.Select(l => l.Trim()).Where(l => CommitSha().IsMatch(l)).Select(l => l.ToLowerInvariant()).ToArray()
            : [];

        string? pushedCommit = null;
        if (!string.IsNullOrWhiteSpace(branch))
        {
            var (lsErr, lsLines) = await GitWithOutputAsync(["ls-remote", "--heads", "origin", branch], path, ct);
            if (lsErr is null)
            {
                var remoteSha = lsLines.Select(l => l.Split('\t', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim())
                    .FirstOrDefault(s => s is not null && CommitSha().IsMatch(s))?.ToLowerInvariant();
                if (remoteSha is not null && !remoteSha.Equals(baseCommit, StringComparison.OrdinalIgnoreCase))
                {
                    // Check local object DB BEFORE any fetch: exit 0 proves the commit originated in this checkout.
                    if (await GitAsync(["cat-file", "-e", $"{remoteSha}^{{commit}}"], path, ct) is null)
                        pushedCommit = remoteSha;
                }
            }
        }

        return changed.Length > 0 || commits.Length > 0 || pushedCommit is not null
            ? new ReviewViolation(changed, commits, pushedCommit)
            : null;
    }

    /// <summary>Whether the owner must change something before publication can work here; another attempt wouldn't help (L2-270).</summary>
    internal static bool NeedsSetup(string blocker) =>
        blocker.Contains("configure the Git", StringComparison.Ordinal) || blocker.Contains("detached revision", StringComparison.Ordinal) ||
        blocker.Contains(NeedsSignIn, StringComparison.Ordinal);

    // No ref is published here. Check the fetched branch, so a newer remote tip is not mistaken for denied access.
    // Do not expose identity data or credential-helper output in the ledger.
    public async Task<string?> CheckPublicationAsync(string path, CancellationToken ct)
    {
        if (await GitAsync(["var", "GIT_AUTHOR_IDENT"], path, ct) is not null)
            return "Git publication failed: configure the Git author name and email on this computer.";
        if (await GitAsync(["var", "GIT_COMMITTER_IDENT"], path, ct) is not null)
            return "Git publication failed: configure the Git committer name and email on this computer.";
        if (await CurrentBranchAsync(path, ct) is not { Length: > 0 } branch)
            return "Git publication failed: select a branch instead of a detached revision.";
        if (await GitAsync(["fetch", "--no-tags", "origin"], path, ct,
                "cannot fetch from origin. Check this computer's network and Git credentials.") is { } fetchError)
            return "Git publication failed: " + fetchError;
        var pushError = await GitAsync(["push", "--dry-run", "origin", $"refs/remotes/origin/{branch}:refs/heads/{branch}"], path, ct,
            "push dry run failed. Check this computer's write access to origin.");
        return pushError is null ? null : "Git publication failed: " + pushError;
    }

    private const string NeedsSignIn = "Sign in to Git on this worker and retry.";
    public const string PushFailed = "Branch push failed: ";

    /// <summary>
    /// Pushes new commits to <c>tutti/&lt;jobId&gt;</c> on the job's remote with the user's git credentials (L2-030 AC5).
    /// Returns nothing to push when HEAD is still the checked-out commit.
    /// </summary>
    public async Task<BranchPush> PushBranchAsync(Guid jobId, string path, string baseCommit, CancellationToken cancellationToken)
    {
        var head = await HeadAsync(path, cancellationToken);
        if (head is null || head == baseCommit) return new BranchPush(null, null, null);
        var branch = $"tutti/{jobId}";
        var error = await GitAsync(["push", "origin", $"HEAD:refs/heads/{branch}"], path, cancellationToken,
            Publication ? "git push failed." : null);
        return error is null ? new BranchPush(branch, head, null) : new BranchPush(null, head, PushFailed + error);
    }

    /// <summary>Use a fixed failure message for publication, where helper output must stay private.</summary>
    public async Task<string?> GitAsync(IReadOnlyList<string> args, string? workingDirectory, CancellationToken cancellationToken,
        string? safeFailure = null)
    {
        var (error, lines) = await GitWithOutputAsync(args, workingDirectory, cancellationToken);
        if (error is null) return null;
        // L2-031 AC7. A second fatal line can mask the helper's original diagnostic.
        if (lines.Any(line => line.StartsWith("fatal: Cannot prompt because user interactivity has been disabled", StringComparison.OrdinalIgnoreCase)
            || (line.StartsWith("fatal: could not read ", StringComparison.OrdinalIgnoreCase)
                && line.EndsWith("terminal prompts disabled", StringComparison.OrdinalIgnoreCase))))
        {
            var operation = args[0] == "push" && args.Contains("--dry-run") ? "push dry run" : args[0];
            return $"Git {operation} needs credentials. {NeedsSignIn}";
        }
        return safeFailure ?? error;
    }

    private async Task<(string? Error, List<string> Lines)> GitWithOutputAsync(IReadOnlyList<string> args, string? workingDirectory, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        var result = await processes.RunAsync(new ProcessSpec("git", args, workingDirectory, GitTimeout, GitEnvironment), line =>
        {
            lock (lines) lines.Add(line);
            return ValueTask.CompletedTask;
        }, cancellationToken);
        if (!result.Started) return ($"git could not be started ({result.StartError})", lines);
        if (result.TimedOut) return ($"git {args[0]} timed out after {GitTimeout.TotalMinutes:0} minutes", lines);
        if (result.ExitCode == 0) return (null, lines);
        return (lines.LastOrDefault(l => l.StartsWith("fatal:", StringComparison.Ordinal) || l.StartsWith("error:", StringComparison.Ordinal))
               ?? lines.LastOrDefault(l => !string.IsNullOrWhiteSpace(l))
               ?? $"git {args[0]} exited with code {result.ExitCode}", lines);
    }
}

/// <summary>The outcome of pushing the job branch: the branch and head commit, or an error.</summary>
public sealed record BranchPush(string? Branch, string? HeadCommit, string? Error);

/// <summary>Deletes workspaces 24 h after their job ends, or at once when free space falls below 1 GiB (L2-029).</summary>
public sealed class WorkspaceJanitor(IWorkspaceProvider provider, LedgerStore store, IDiskSpace disk, IAppDataPaths paths, TimeProvider time, ILogger<WorkspaceJanitor> logger)
    : BackgroundService
{
    public static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);
    public static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(15);
    public const long LowDiskBytes = 1L << 30;

    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        var lowDisk = disk.FreeBytes(paths.DataDirectory) < LowDiskBytes;
        var now = time.GetUtcNow();
        foreach (var jobId in await provider.ListAsync(cancellationToken))
        {
            var job = store.GetJob(jobId);
            var finished = job is null || job.Status.IsTerminal();
            var old = job?.CompletedAt is not { } ended || now - ended >= KeepFor;
            if (!finished || !(old || lowDisk)) continue;
            try
            {
                await provider.DeleteAsync(jobId, cancellationToken);
                logger.LogInformation("Deleted workspace of job {JobId}{Reason}", jobId, lowDisk ? " (low disk space)" : "");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not delete workspace of job {JobId}", jobId);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await SweepAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogError(ex, "Workspace clean-up failed"); }
            try { await Task.Delay(SweepEvery, time, stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }
}

using System.Text.RegularExpressions;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Workspaces;

/// <summary>
/// Job folders under <c>&lt;data&gt;/workspaces/&lt;jobId&gt;</c> (L2-029). Each is created empty, readable only by
/// the user on Unix, and every path is checked to stay under the workspaces root (AC3).
/// </summary>
public sealed partial class WorkspaceProvider(IAppDataPaths paths) : IWorkspaceProvider
{
    public string Root => Path.Combine(paths.DataDirectory, "workspaces");

    /// <summary>How long to wait for a locked folder: Windows releases files a moment after a process ends.</summary>
    public TimeSpan LockWait { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Renames a folder. Tests replace it to act as a program that locks one.</summary>
    public Action<string, string> Move { get; init; } = Directory.Move;

    public string PathFor(Guid jobId)
    {
        var root = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(root, jobId.ToString("N")));
        if (!path.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidOperationException("Workspace path escapes the workspaces folder.");
        return path;
    }

    /// <summary>The folder in use: the newest copy, or the usual one when there is no copy (L2-353).</summary>
    public string? Find(Guid jobId) => Folders(jobId).LastOrDefault();

    public async Task<string> CreateAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = PathFor(jobId);
        // Preserve every checkout, including unpushed commits. One that can't be moved stays where it is,
        // and never falls back to deletion (L2-029 AC6).
        foreach (var old in Folders(jobId)) await TrySetAsideAsync(old, cancellationToken);
        // A new copy comes after every locked one, so that Find gives the newest.
        var locked = Folders(jobId);
        if (locked.Count > 0 || Taken(path))
        {
            var copy = locked.Select(CopyOf).DefaultIfEmpty(0).Max() + 1;
            while (Taken(path = $"{PathFor(jobId)}.copy-{copy}")) copy++;
        }
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    public async Task<bool> IsFreeAsync(string path, CancellationToken cancellationToken)
    {
        // Other systems move a folder that is in use.
        if (Move == Directory.Move && !OperatingSystem.IsWindows()) return true;
        if (await TrySetAsideAsync(path, cancellationToken) is not { } aside) return false;
        return await TryMoveAsync(aside, path, cancellationToken) && !Worker.JobInputs.Beside(path).Any();
    }

    /// <summary>Moves a folder to a saved attempt, and deletes what only that attempt needed. Null when it is locked.</summary>
    private async Task<string?> TrySetAsideAsync(string path, CancellationToken ct)
    {
        var aside = $"{PathFor(IdOf(path))}.attempt-{Guid.NewGuid():N}";
        if (!await TryMoveAsync(path, aside, ct)) return null;
        foreach (var beside in Worker.JobInputs.Beside(path).ToArray())
            try { ForceDelete(beside); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // its name stays taken
        return aside;
    }

    private async Task<bool> TryMoveAsync(string from, string to, CancellationToken ct)
    {
        for (var start = TimeProvider.System.GetTimestamp(); ;)
        {
            try { Move(from, to); return true; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (TimeProvider.System.GetElapsedTime(start) >= LockWait) return false;
            }
            await Task.Delay(100, ct);
        }
    }

    private static bool Taken(string path) => Directory.Exists(path) || Worker.JobInputs.Beside(path).Any();

    /// <summary>The job's folders that are not set aside, oldest first.</summary>
    private List<string> Folders(Guid jobId)
    {
        var path = PathFor(jobId);
        var found = !Directory.Exists(Root) ? [] : Directory.EnumerateDirectories(Path.GetFullPath(Root), $"{jobId:N}.copy-*")
            .Where(f => CopyOf(f) > 0).OrderBy(CopyOf).ToList();
        if (Directory.Exists(path)) found.Insert(0, path);
        return found;
    }

    public Task DeleteAsync(Guid jobId, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(Root)) return Task.CompletedTask;
        Exception? locked = null;
        // What is beside a folder goes first, so that the job is still listed when something is locked.
        foreach (var entry in Directory.GetFileSystemEntries(Root, $"{jobId:N}*").Where(e => IdOf(e) == jobId)
            .OrderBy(e => WorkspaceId(e) == jobId))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try { if (File.Exists(entry)) File.Delete(entry); else ForceDelete(entry); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { locked ??= ex; }
        }
        return locked is null ? Task.CompletedTask : Task.FromException(new IOException("A folder of the job is still in use.", locked));
    }

    public Task<IReadOnlyList<Guid>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>(!Directory.Exists(Root) ? [] : Directory.EnumerateDirectories(Root)
            .Select(IdOf).Where(id => id != Guid.Empty).Distinct().ToList());

    // <jobId>, <jobId>.copy-<n>, what is beside either, and <jobId>.attempt-<id> for one that was set aside.
    [GeneratedRegex(@"^(?<id>[0-9a-f]{32})(\.copy-(?<copy>[1-9][0-9]{0,8}))?(?<beside>\.inputs|\.folders|\.tools|\.json|\.json\.tmp)?$|^(?<id>[0-9a-f]{32})\.attempt-[0-9a-f]{32}$", RegexOptions.IgnoreCase)]
    private static partial Regex Name();

    private static Guid IdOf(string path) => Name().Match(Path.GetFileName(path)) is { Success: true } m ? Guid.ParseExact(m.Groups["id"].Value, "N") : Guid.Empty;

    private static Guid WorkspaceId(string path) => Name().Match(Path.GetFileName(path)).Groups["beside"].Success ? Guid.Empty : IdOf(path);

    private static int CopyOf(string path) => Name().Match(Path.GetFileName(path)) is { Success: true } m && m.Groups["copy"].Success && !m.Groups["beside"].Success
        ? int.Parse(m.Groups["copy"].Value, System.Globalization.CultureInfo.InvariantCulture) : 0;

    /// <summary>
    /// Deletes a folder whatever a job left in it: read-only entries, names that Windows can't open normally and links,
    /// which are never followed (L2-354). When something is in use, the rest is still deleted before this throws.
    /// </summary>
    public static void ForceDelete(string path)
    {
        path = Exact(path);
        var folders = new Stack<string>([path]);
        while (folders.TryPop(out var folder))
        {
            if (!OperatingSystem.IsWindows()) // Input folders are read-only too (L2-287).
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
            {
                var link = entry.Attributes.HasFlag(FileAttributes.ReparsePoint);
                if (entry is DirectoryInfo && !link) folders.Push(entry.FullName);
                if (!OperatingSystem.IsWindows()) continue;
                try
                {
                    if (entry.Attributes.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(entry.FullName, entry.Attributes & ~FileAttributes.ReadOnly);
                    // The recursive delete below can't remove a junction. This removes the link alone.
                    if (link && entry is DirectoryInfo) Directory.Delete(entry.FullName);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // the delete below reports it
            }
        }
        Directory.Delete(path, recursive: true);
    }

    /// <summary>On Windows, a path that is used as it is. Otherwise "name." means "name", and "nul" is a device.</summary>
    private static string Exact(string path)
    {
        path = Path.GetFullPath(path);
        if (!OperatingSystem.IsWindows() || path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;
        return path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;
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
    /// <summary>Exit code of the failed Git command, when one exited non-zero (L2-029 AC7).</summary>
    public int? ExitCode { get; init; }
}

/// <summary>Creates a job's workspace and checks out its repository with the user's own git (L2-029).</summary>
public sealed partial class JobWorkspaces(
    IWorkspaceProvider provider,
    IProcessRunner processes,
    IProcessEnvironment? host = null,
    Security.Redactor? redactor = null)
{
    public static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(10);
    public const string CheckoutFailed = "Repository checkout failed: ";
    private const int MaxPartLength = 240;
    private const int MaxDiagnosticLength = 512;
    private const int MaxErrorLength = 600;

    private bool Publication { get; init; }
    private bool? WindowsOverride { get; init; }
    private bool IsWindows => WindowsOverride ?? host?.IsWindows ?? OperatingSystem.IsWindows();

    // ProcessRunner overlays these keys on the inherited environment. Omitting GCM_INTERACTIVE
    // preserves both the Windows desktop helper default and an explicit user opt-out (L2-031 AC6).
    public JobWorkspaces ForPublication(bool windows) => new(provider, processes, host, redactor)
    {
        Publication = true,
        WindowsOverride = windows,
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

    [GeneratedRegex(@"(?<=\b[a-zA-Z][a-zA-Z0-9+.\-]*://)[^/\s@'""]+@")]
    private static partial Regex UrlUserInfo();

    [GeneratedRegex(@"(?<=\b[Bb]asic\s+)[A-Za-z0-9+/=]{8,}")]
    private static partial Regex BasicAuth();

    [GeneratedRegex(@"[\r\n\t]+")]
    private static partial Regex WhitespaceRun();

    [GeneratedRegex(@"  +")]
    private static partial Regex MultiSpace();

    private string[] WithLongPathsIfWindows(string[] args) =>
        IsWindows && args.Length > 0 && args[0] is "clone" or "checkout"
            ? ["-c", "core.longpaths=true", .. args]
            : args;

    /// <param name="self">This computer, so that a job it ran before can go on in the same checkout (L2-274).</param>
    public async Task<PreparedWorkspace> PrepareAsync(JobState job, CancellationToken cancellationToken, Guid? self = null)
    {
        if (provider.Find(job.JobId) is not null) await processes.StopLeftoversAsync(job.JobId); // L2-353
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
                WithLongPathsIfWindows(["checkout", "--quiet", "--detach", "FETCH_HEAD"]),
            ]
            : [WithLongPathsIfWindows(["clone", "--depth", "1", "--no-tags", .. repo.Ref is { } branch ? new[] { "--branch", branch } : [], "--", repo.Url, path])];

        // The agent runs plain Git commands after the invocation-scoped checkout override expires.
        if (IsWindows) steps = [.. steps, ["config", "--local", "core.longpaths", "true"]];
        foreach (var args in steps)
        {
            var op = GitOperation(args);
            var (error, exitCode) = await GitWithExitCodeAsync(args, op == "clone" ? null : path, cancellationToken,
                workspacePath: path,
                safeFailure: Publication ? code => $"git {op} failed{(code is { } c ? $" (exit {c})" : "")}." : null);
            if (error is not null) return new PreparedWorkspace(path, CheckoutFailed + error) { ExitCode = exitCode };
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
        var (error, _) = await GitWithExitCodeAsync(args, workingDirectory, cancellationToken,
            workspacePath: workingDirectory,
            safeFailure: safeFailure is null ? null : _ => safeFailure);
        return error;
    }

    private async Task<(string? Error, int? ExitCode)> GitWithExitCodeAsync(
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken,
        string? workspacePath = null,
        Func<int?, string>? safeFailure = null)
    {
        var (error, lines, exitCode) = await GitRunAsync(args, workingDirectory, cancellationToken, workspacePath);
        if (error is null) return (null, null);
        // L2-031 AC7. A second fatal line can mask the helper's original diagnostic.
        if (lines.Any(line => line.StartsWith("fatal: Cannot prompt because user interactivity has been disabled", StringComparison.OrdinalIgnoreCase)
            || (line.StartsWith("fatal: could not read ", StringComparison.OrdinalIgnoreCase)
                && line.EndsWith("terminal prompts disabled", StringComparison.OrdinalIgnoreCase))))
        {
            var op = GitOperation(args);
            var operation = op == "push" && args.Contains("--dry-run") ? "push dry run" : op;
            return ($"Git {operation} needs credentials. {NeedsSignIn}", exitCode);
        }
        return (safeFailure is null ? error : safeFailure(exitCode), exitCode);
    }

    private async Task<(string? Error, List<string> Lines)> GitWithOutputAsync(IReadOnlyList<string> args, string? workingDirectory, CancellationToken cancellationToken)
    {
        var (error, lines, _) = await GitRunAsync(args, workingDirectory, cancellationToken, workingDirectory);
        return (error, lines);
    }

    private async Task<(string? Error, List<string> Lines, int? ExitCode)> GitRunAsync(
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken,
        string? workspacePath)
    {
        var lines = new List<string>();
        var result = await processes.RunAsync(new ProcessSpec("git", args, workingDirectory, GitTimeout, GitEnvironment), line =>
        {
            lock (lines) lines.Add(line);
            return ValueTask.CompletedTask;
        }, cancellationToken);
        var op = GitOperation(args);
        if (!result.Started)
            return (Bound($"git could not be started ({SanitizeGitText(result.StartError ?? "unknown error", workspacePath)})", MaxErrorLength), lines, null);
        if (result.TimedOut)
            return ($"git {op} timed out after {GitTimeout.TotalMinutes:0} minutes", lines, null);
        if (result.ExitCode == 0) return (null, lines, 0);
        return (FormatGitFailure(op, result.ExitCode, lines, workspacePath), lines, result.ExitCode);
    }

    internal static string GitOperation(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg is "-c" or "-C" or "--git-dir" or "--work-tree" or "--namespace") { i++; continue; }
            if (arg.StartsWith('-')) continue;
            return arg;
        }
        return args.Count > 0 ? args[0] : "git";
    }

    private string FormatGitFailure(string operation, int exitCode, IReadOnlyList<string> lines, string? workspacePath)
    {
        string? firstSpecific = null;
        string? firstRemote = null;
        string? firstOther = null;
        string? finalFatal = null;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("fatal:", StringComparison.OrdinalIgnoreCase))
            {
                finalFatal = line;
                if (firstSpecific is null && !IsGenericCheckoutFatal(line)) firstSpecific = line;
                continue;
            }
            if (line.StartsWith("error:", StringComparison.OrdinalIgnoreCase))
            {
                firstSpecific ??= line;
                continue;
            }
            if (IsNoiseLine(line)) continue;
            if (line.StartsWith("remote:", StringComparison.OrdinalIgnoreCase))
            {
                firstRemote ??= line;
                continue;
            }
            firstOther ??= line;
        }

        firstSpecific ??= firstRemote ?? firstOther;

        var safeSpecific = firstSpecific is null ? null : SanitizeGitText(firstSpecific, workspacePath);
        var safeFatal = finalFatal is null ? null : SanitizeGitText(finalFatal, workspacePath);
        if (string.IsNullOrEmpty(safeSpecific)) safeSpecific = null;
        if (string.IsNullOrEmpty(safeFatal)) safeFatal = null;

        string detail;
        if (safeSpecific is not null && safeFatal is not null)
        {
            detail = string.Equals(safeSpecific, safeFatal, StringComparison.Ordinal)
                ? Bound(safeSpecific, MaxDiagnosticLength)
                : $"{Bound(safeSpecific, MaxPartLength)}; {Bound(safeFatal, MaxPartLength)}";
        }
        else if (safeSpecific is not null)
        {
            detail = Bound(safeSpecific, MaxDiagnosticLength);
        }
        else if (safeFatal is not null)
        {
            detail = $"cause unknown; {Bound(safeFatal, MaxPartLength)}";
        }
        else
        {
            detail = "cause unknown";
        }

        return Bound($"git {operation} failed (exit {exitCode}): {detail}", MaxErrorLength);
    }

    private static bool IsGenericCheckoutFatal(string line)
    {
        var normalized = line.Trim().TrimEnd('.');
        return normalized.Equals("fatal: unable to checkout working tree", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("fatal: checkout failed", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNoiseLine(string line) =>
        line.StartsWith("Cloning into ", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Receiving objects:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Resolving deltas:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Updating files:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Enumerating objects:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Counting objects:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Compressing objects:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Unpacking objects:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Checking out files:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Filtering content:", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("warning: Clone succeeded, but checkout failed", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("You can inspect what was checked out with", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("and retry with", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("From ", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("* [new branch]", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("* branch", StringComparison.OrdinalIgnoreCase);

    private string SanitizeGitText(string text, string? workspacePath)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var clean = UrlUserInfo().Replace(text, "[REDACTED]@");
        clean = BasicAuth().Replace(clean, "[REDACTED]");
        clean = redactor is not null ? redactor.Redact(clean) : Security.Redactor.RedactKnownTokens(clean);
        if (!string.IsNullOrWhiteSpace(workspacePath))
        {
            clean = StripAbsoluteRoot(clean, workspacePath, "<workspace>");
            var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(workspacePath));
            if (!string.IsNullOrWhiteSpace(parent))
                clean = StripAbsoluteRoot(clean, parent, "<workspaces>");
        }
        clean = WhitespaceRun().Replace(clean, " ");
        clean = MultiSpace().Replace(clean, " ");
        return clean.Trim();
    }

    private static string StripAbsoluteRoot(string text, string root, string placeholder)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(root);
        if (trimmed.Length == 0) return text;
        var pattern = PathPattern(trimmed);
        var regex = new Regex(pattern, RegexOptions.CultureInvariant | (OperatingSystem.IsLinux() ? RegexOptions.None : RegexOptions.IgnoreCase));
        return regex.Replace(text, m => m.Groups["sep"].Success ? (placeholder == "<workspace>" ? "" : placeholder + "/") : placeholder);
    }

    private static string PathPattern(string path)
    {
        const string separator = @"(?:/|\\+)";
        var parts = path.Split(['/', '\\']);
        string first;
        if (parts[0].Length == 2 && parts[0][1] == ':')
        {
            first = $@"(?:\\\\\?\\)?(?:{parts[0][0]}:|(?<![A-Za-z0-9])/{parts[0][0]})";
        }
        else if (parts is ["", "private", "var" or "tmp" or "etc", ..])
        {
            first = $"(?:{separator}private)?";
            parts = parts[1..];
        }
        else
        {
            first = Regex.Escape(parts[0]);
        }
        return first + string.Concat(parts.Skip(1).Select(p => separator + Regex.Escape(p))) + @"(?:(?<sep>(?:/|\\+))|(?![\p{L}\p{N}_-]))";
    }

    private static string Bound(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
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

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

    public Task<string> CreateAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = PathFor(jobId);
        if (Directory.Exists(path)) ForceDelete(path);
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return Task.FromResult(path);
    }

    public Task DeleteAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = PathFor(jobId);
        if (Directory.Exists(path)) ForceDelete(path);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>(!Directory.Exists(Root) ? [] : Directory.EnumerateDirectories(Root)
            .Select(d => Guid.TryParseExact(Path.GetFileName(d), "N", out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty).ToList());

    /// <summary>Deletes a folder even when git left read-only files in it (Windows).</summary>
    public static void ForceDelete(string path)
    {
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

/// <summary>A prepared workspace, or why it could not be prepared.</summary>
public sealed record PreparedWorkspace(string? Path, string? Error)
{
    public bool Succeeded => Error is null;
}

/// <summary>Creates a job's workspace and checks out its repository with the user's own git (L2-029).</summary>
public sealed partial class JobWorkspaces(IWorkspaceProvider provider, IProcessRunner processes)
{
    public static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(10);
    public const string CheckoutFailed = "Repository checkout failed: ";

    /// <summary>No prompts: git fails instead of waiting for a password nobody will type (L2-031).</summary>
    public static readonly IReadOnlyDictionary<string, string?> GitEnvironment = new Dictionary<string, string?>
    {
        ["GIT_TERMINAL_PROMPT"] = "0",
        ["GCM_INTERACTIVE"] = "never",
    };

    [GeneratedRegex("^[0-9a-fA-F]{40}$")]
    private static partial Regex CommitSha();

    public async Task<PreparedWorkspace> PrepareAsync(JobState job, CancellationToken cancellationToken)
    {
        var path = await provider.CreateAsync(job.JobId, cancellationToken);
        if (job.Draft.Repository is not { } repo) return new PreparedWorkspace(path, null);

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
            var error = await GitAsync(args, steps.Length == 1 ? null : path, cancellationToken);
            if (error is not null) return new PreparedWorkspace(path, CheckoutFailed + error);
        }
        return new PreparedWorkspace(path, null);
    }

    /// <summary>Runs git; returns null on success, otherwise its last meaningful error line.</summary>
    public async Task<string?> GitAsync(IReadOnlyList<string> args, string? workingDirectory, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        var result = await processes.RunAsync(new ProcessSpec("git", args, workingDirectory, GitTimeout, GitEnvironment), line =>
        {
            lock (lines) lines.Add(line);
            return ValueTask.CompletedTask;
        }, cancellationToken);
        if (!result.Started) return $"git could not be started ({result.StartError})";
        if (result.TimedOut) return $"git {args[0]} timed out after {GitTimeout.TotalMinutes:0} minutes";
        if (result.ExitCode == 0) return null;
        return lines.LastOrDefault(l => l.StartsWith("fatal:", StringComparison.Ordinal) || l.StartsWith("error:", StringComparison.Ordinal))
               ?? lines.LastOrDefault(l => !string.IsNullOrWhiteSpace(l))
               ?? $"git {args[0]} exited with code {result.ExitCode}";
    }
}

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

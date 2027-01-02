using System.Text.Json;
using Tutti.Node.Ledger;

namespace Tutti.Node.Workspaces;

/// <summary>
/// What this computer remembers about a job's checkout, so the job's next attempt can go on in it (L2-274). It stays in a
/// file beside the checkout: it means nothing on another computer, and the agent's own folder can't change it.
/// </summary>
public sealed record CheckoutRecord(string? Url, string? Ref, string? BaseCommit, string? Branch)
{
    public string? Agent { get; init; }
    public string? Session { get; init; }
    /// <summary>What the session had used in all when its last run ended: agents count on from there.</summary>
    public Agents.SessionTotals? Totals { get; init; }
    /// <summary>The <see cref="JobState.AttemptCount"/> of each attempt that went on in this checkout.</summary>
    public IReadOnlyList<int> ContinuedAt { get; init; } = [];
    /// <summary>The agent's process, which may outlive a node that crashed.</summary>
    public int? ProcessId { get; init; }
    public DateTimeOffset? ProcessStartedAt { get; init; }
}

public sealed partial class JobWorkspaces
{
    /// <summary>After this many failed attempts in the same checkout, the next one starts clean.</summary>
    public const int MaxContinued = 2;
    private const int MaxNoted = 30;

    internal async Task<bool> StopInterruptedAsync(Guid jobId)
    {
        await processes.StopLeftoversAsync(jobId);
        if (provider.Find(jobId) is not { } path || ReadRecord(path) is not { } record) return false;
        return record is { ProcessId: { } pid, ProcessStartedAt: { } since }
            && await processes.StopLeftoverAsync(pid, since);
    }

    private static string RecordPath(string workspace) => workspace + ".json";

    public static CheckoutRecord? ReadRecord(string workspace)
    {
        try { return JsonSerializer.Deserialize<CheckoutRecord>(File.ReadAllText(RecordPath(workspace))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>Replaces the record in one step, so a crash leaves the old one or the new one.</summary>
    public static void WriteRecord(string workspace, CheckoutRecord record)
    {
        var temporary = RecordPath(workspace) + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(record));
        File.Move(temporary, RecordPath(workspace), overwrite: true);
    }

    /// <summary>
    /// The checkout that the job's previous run left on this computer, when the next attempt can go on in it. Null means
    /// a clean start; the old checkout is then set aside, never deleted.
    /// </summary>
    private async Task<PreparedWorkspace?> ContinueAsync(JobState job, CancellationToken ct)
    {
        // L2-338 AC5: retries of a review-only job always start from a clean checkout.
        if (job.Draft.ReviewOnly) return null;
        if (provider.Find(job.JobId) is not { } path || ReadRecord(path) is not { } record) return null;
        // A node that crashed can leave its agent working in the folder.
        if (record is { ProcessId: { } pid, ProcessStartedAt: { } since } && !await processes.StopLeftoverAsync(pid, since))
            return new PreparedWorkspace(path, CheckoutFailed + "the agent of the previous run could not be stopped.");
        if (record.Url != job.Draft.Repository?.Url || record.Ref != job.Draft.Repository?.Ref
            || record.ContinuedAt.Count(a => a < job.AttemptCount) >= MaxContinued) return null;
        if (!await provider.IsFreeAsync(path, ct)) return null; // L2-353
        if (record.Url is not null && !await IntactAsync(path, record, ct)) return null;

        record = record with { ContinuedAt = [.. record.ContinuedAt.Append(job.AttemptCount).Distinct()], ProcessId = null, ProcessStartedAt = null };
        WriteRecord(path, record);
        return new PreparedWorkspace(path, null, record.BaseCommit) { Record = record, Kept = await NotesAsync(path, record, ct) };
    }

    private async Task<bool> IntactAsync(string path, CheckoutRecord record, CancellationToken ct)
    {
        var git = Path.Combine(path, ".git");
        if (record.BaseCommit is not { } start || !Directory.Exists(git)) return false;
        // The process that held these locks is gone.
        try { foreach (var name in new[] { "index.lock", "HEAD.lock", "config.lock", "shallow.lock" }) File.Delete(Path.Combine(git, name)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        var (_, origin) = await GitWithOutputAsync(["config", "--get", "remote.origin.url"], path, ct);
        return origin.LastOrDefault() == record.Url
            && await GitAsync(["merge-base", "--is-ancestor", start, "HEAD"], path, ct) is null
            // A publication goes to the branch that was checked out; an ordinary job may work on a branch of its own.
            && (!Publication || await CurrentBranchAsync(path, ct) == record.Branch)
            && await GitAsync(["status", "--porcelain"], path, ct) is null
            // A power cut can lose the newest objects.
            && await GitAsync(["fsck", "--connectivity-only", "--no-dangling", "--no-progress"], path, ct) is null;
    }

    /// <summary>The commits and uncommitted files that the next attempt finds, for its prompt.</summary>
    internal async Task<string> NotesAsync(string path, CheckoutRecord record, CancellationToken ct)
    {
        if (record.BaseCommit is not { } start) return "";
        var (_, commits) = await GitWithOutputAsync(["log", "--format=%h %s", "-n", $"{MaxNoted + 1}", $"{start}..HEAD"], path, ct);
        var (_, changes) = await GitWithOutputAsync(["status", "--porcelain"], path, ct);
        static string Section(string title, List<string> lines) => lines.Count == 0 ? "" :
            $"{title}:\n{string.Join('\n', lines.Take(MaxNoted).Select(l => "- " + l.Trim()))}{(lines.Count > MaxNoted ? "\n- and more" : "")}\n";
        return Section("Commits since the start", commits) + Section("Uncommitted files", changes);
    }
}

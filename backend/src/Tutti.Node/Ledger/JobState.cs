using System.Text.Json.Serialization;
using Tutti.Node.Jobs;

namespace Tutti.Node.Ledger;

/// <summary>Job statuses (L2 conventions). Written in PascalCase on the wire, for example <c>"Queued"</c>.</summary>
public enum JobStatus { Blocked, Queued, Running, Succeeded, Failed, Cancelled }

public static class JobStatuses
{
    public static bool IsTerminal(this JobStatus status) => status is JobStatus.Succeeded or JobStatus.Failed or JobStatus.Cancelled;

    public static bool IsActive(this JobStatus status) => status is JobStatus.Blocked or JobStatus.Queued or JobStatus.Running;
}

public sealed record JobResult(string? Summary, int? ExitCode, string? Branch, string? HeadCommit, System.Text.Json.JsonElement? Output = null,
    IReadOnlyList<Jobs.OutputError>? OutputErrors = null);

/// <summary>A job's state: a pure function of its ledger events (L2-016).</summary>
public sealed record JobState
{
    public Guid JobId { get; init; }
    public JobDraft Draft { get; init; } = new();
    [JsonConverter(typeof(JsonStringEnumConverter<JobStatus>))]
    public JobStatus Status { get; init; }
    public Guid CreatedBy { get; init; }
    /// <summary>The client program that sent the job (L2-062), or null for a job from the UI.</summary>
    public JobClient? Client { get; init; }
    public Guid? RetryOf { get; init; }
    /// <summary>The node that owns the current or last run.</summary>
    public Guid? Node { get; init; }
    /// <summary>Attempts used up: runs that failed, expired or were interrupted. The running attempt is <c>AttemptCount + 1</c>.</summary>
    public int AttemptCount { get; init; }
    public bool CancelRequested { get; init; }

    /// <summary>The client that cancelled the job, when a client did (L2-067).</summary>
    public JobClient? CancelledBy { get; init; }

    /// <summary>The client's Idempotency-Key the job was sent with (L2-068).</summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>Each time the key arrived, creation first (L2-068); null for a job sent without a key.</summary>
    public IReadOnlyList<DateTimeOffset>? ReceivedAt { get; init; }

    /// <summary>The client's callback (L2-073): its address, state and attempts; null for a job without one.</summary>
    public JobCallback? Callback { get; init; }

    /// <summary>
    /// Why no computer has taken this queued job (L2-069): set only on <c>GET /api/jobs/{id}</c>'s answer, worked out
    /// as it is read, never by the reducer, so it is neither stored nor replicated.
    /// </summary>
    public Scheduling.JobWaiting? Waiting { get; init; }
    public long CreatedTimestamp { get; init; }
    public long UpdatedTimestamp { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public DateTimeOffset? LastHeartbeatAt { get; init; }
    public JobResult? Result { get; init; }
    /// <summary>Why the job is Cancelled or Failed when no result says so, e.g. <c>dependency-failed: …</c>.</summary>
    public string? Reason { get; init; }
    public Guid? SupersededBy { get; init; }
}

/// <summary>
/// A job's callback as every computer shows it (L2-073): the address, <see cref="State"/> (<c>waiting</c>, <c>sent</c>,
/// <c>retrying</c> or <c>failed</c>), each attempt, and how many tries are made. Never the secret.
/// </summary>
public sealed record JobCallback(string Url, string State, IReadOnlyList<JobCallbackAttempt> Attempts, int MaxAttempts)
{
    public const string Waiting = "waiting";
    public const string Sent = "sent";
    public const string Retrying = "retrying";
    public const string Failed = "failed";

    /// <summary>How many tries a callback gets: one for now; retries arrive with L2-074.</summary>
    public const int Tries = 1;
}

/// <summary>One try: when, the result in words ("200 OK in 184 ms"), the HTTP status, how long it took, whether a 2xx came back, and whether it was sent at all.</summary>
public sealed record JobCallbackAttempt(DateTimeOffset At, string Result, int? Status, int? Ms, bool Delivered, bool Sent);

/// <summary>Orders events by (HLC timestamp, origin node ID, sequence number) — the same on every node.</summary>
public sealed class EventOrder : IComparer<LedgerEvent>
{
    public static EventOrder Instance { get; } = new();

    public int Compare(LedgerEvent? x, LedgerEvent? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        var c = x.Timestamp.CompareTo(y.Timestamp);
        if (c != 0) return c;
        c = x.Origin.CompareTo(y.Origin);
        return c != 0 ? c : x.Sequence.CompareTo(y.Sequence);
    }
}

/// <summary>What a Blocked job's dependencies decided, and when (the HLC timestamp of the deciding dependency's change).</summary>
public sealed record DependencyOutcome(JobStatus Status, string? Reason, long Timestamp)
{
    /// <summary>
    /// L2-032: Cancelled with <c>dependency-failed: &lt;id&gt;</c> when a dependency is Failed or Cancelled (the earliest
    /// such change), Queued when every dependency is Succeeded (at the latest success), otherwise still undecided.
    /// </summary>
    public static DependencyOutcome? Of(IReadOnlyList<Guid> dependsOn, Func<Guid, JobState?> lookup)
    {
        var states = dependsOn.Select(id => (Id: id, State: lookup(id))).ToList();
        var failed = states.Where(d => d.State?.Status is JobStatus.Failed or JobStatus.Cancelled)
            .OrderBy(d => d.State!.UpdatedTimestamp).ThenBy(d => d.Id).FirstOrDefault();
        if (failed.State is not null) return new(JobStatus.Cancelled, $"dependency-failed: {failed.Id}", failed.State.UpdatedTimestamp);
        if (states.Count > 0 && states.All(d => d.State?.Status == JobStatus.Succeeded))
            return new(JobStatus.Queued, null, states.Max(d => d.State!.UpdatedTimestamp));
        return null;
    }
}

/// <summary>Folds a job's events into its state (L2-016).</summary>
public static class JobReducer
{
    /// <summary>
    /// Computes the state from any ordering of the job's events; duplicates are ignored. <paramref name="dependencies"/>
    /// gives the outcome of a Blocked job's dependencies (L2-032), applied at the point in HLC order where it happened.
    /// </summary>
    public static JobState? Reduce(IEnumerable<LedgerEvent> events, Func<JobState, DependencyOutcome?>? dependencies = null)
    {
        JobState? state = null;
        foreach (var e in events.DistinctBy(e => (e.Origin, e.Sequence)).Order(EventOrder.Instance))
        {
            if (dependencies is not null && state is { Status: JobStatus.Blocked } && dependencies(state) is { } early && early.Timestamp < e.Timestamp)
                state = Unblock(state, early);
            state = Apply(state, e);
        }
        if (dependencies is not null && state is { Status: JobStatus.Blocked } && dependencies(state) is { } outcome)
            state = Unblock(state, outcome);
        return state;
    }

    /// <summary>A Blocked job's dependencies all succeeded (Queued) or one failed or was cancelled (Cancelled).</summary>
    public static JobState Unblock(JobState state, DependencyOutcome outcome) => outcome.Status == JobStatus.Queued
        ? state with { Status = JobStatus.Queued, UpdatedTimestamp = Math.Max(state.UpdatedTimestamp, outcome.Timestamp) }
        : state with
        {
            Status = JobStatus.Cancelled,
            Reason = outcome.Reason,
            CompletedAt = HybridTimestamp.ToDateTime(outcome.Timestamp),
            UpdatedTimestamp = Math.Max(state.UpdatedTimestamp, outcome.Timestamp),
        };

    /// <summary>Applies one event that sorts after every event already applied.</summary>
    public static JobState? Apply(JobState? state, LedgerEvent e)
    {
        if (e is JobSnapshot snapshot) return snapshot.State; // L2-019: a compacted job's final state
        if (e is JobCreated created)
        {
            if (state is not null) return state; // a job is created once
            return new JobState
            {
                JobId = created.JobId,
                Draft = created.Draft,
                Status = created.Draft.DependsOn.Count > 0 ? JobStatus.Blocked : JobStatus.Queued,
                CreatedBy = created.Origin,
                Client = created.Client,
                RetryOf = created.RetryOf,
                CreatedTimestamp = created.Timestamp,
                UpdatedTimestamp = created.Timestamp,
                CreatedAt = HybridTimestamp.ToDateTime(created.Timestamp),
                IdempotencyKey = created.IdempotencyKey,
                ReceivedAt = created.IdempotencyKey is null ? null : [HybridTimestamp.ToDateTime(created.Timestamp)],
                Callback = created.CallbackUrl is null ? null : new JobCallback(created.CallbackUrl, JobCallback.Waiting, [], JobCallback.Tries),
            };
        }

        // L2-073: a callback is tried after the job ends, so its attempts apply to a finished job.
        if (e is CallbackAttempted attempted)
        {
            if (state?.Callback is not { } callback) return state;
            var attempt = new JobCallbackAttempt(HybridTimestamp.ToDateTime(e.Timestamp), attempted.Result, attempted.Status, attempted.DurationMs,
                attempted.Delivered, attempted.Sent);
            return state with
            {
                Callback = callback with { State = attempted.State, Attempts = [.. callback.Attempts, attempt] },
                UpdatedTimestamp = Math.Max(state.UpdatedTimestamp, e.Timestamp),
            };
        }

        // L2-068: a repeat of the key is recorded whatever the job's status, even after it finished.
        if (e is JobKeyReceived)
        {
            if (state is null) return state;
            return state with
            {
                ReceivedAt = [.. state.ReceivedAt ?? [state.CreatedAt], HybridTimestamp.ToDateTime(e.Timestamp)],
                UpdatedTimestamp = Math.Max(state.UpdatedTimestamp, e.Timestamp),
            };
        }

        // Events that sort before creation cannot be applied; a terminal job never changes (AC2).
        if (state is null || state.Status.IsTerminal()) return state;

        var at = HybridTimestamp.ToDateTime(e.Timestamp);
        var next = e switch
        {
            JobClaimed c when state.Status == JobStatus.Queued =>
                state with { Status = JobStatus.Running, Node = c.Node, StartedAt = null, LastHeartbeatAt = at },
            JobStarted s when IsRunOf(state, s.Node) => state with { StartedAt = at, LastHeartbeatAt = at },
            JobHeartbeat h when IsRunOf(state, h.Node) => state with { LastHeartbeatAt = at },
            JobCompleted c when IsRunOf(state, c.Node) => state with
            {
                Status = c.Outcome == JobOutcome.Succeeded ? JobStatus.Succeeded : JobStatus.Failed,
                AttemptCount = c.Outcome == JobOutcome.Failed ? state.AttemptCount + 1 : state.AttemptCount,
                CompletedAt = at,
                Result = new JobResult(c.Summary, c.ExitCode, c.Branch, c.HeadCommit, c.Output, c.OutputErrors),
            },
            JobCancelRequested r when state.Status is JobStatus.Blocked or JobStatus.Queued =>
                state with { Status = JobStatus.Cancelled, CancelRequested = true, CompletedAt = at, Reason = "cancelled", CancelledBy = state.CancelledBy ?? r.Client },
            JobCancelRequested r => state with { CancelRequested = true, CancelledBy = state.CancelledBy ?? r.Client },
            JobCancelled c => state with { Status = JobStatus.Cancelled, CompletedAt = at, Reason = c.Reason ?? "cancelled" },
            JobRequeued r when IsRunOf(state, r.Node) && state.CancelRequested => state with
            {
                Status = JobStatus.Cancelled, CompletedAt = at, Reason = "cancelled",
            },
            JobRequeued r when IsRunOf(state, r.Node) => state with
            {
                Status = JobStatus.Queued,
                Node = null,
                StartedAt = null,
                LastHeartbeatAt = null,
                AttemptCount = r.ConsumesAttempt ? state.AttemptCount + 1 : state.AttemptCount,
                Reason = r.Reason,
            },
            JobSuperseded { Node: not null } => null, // L2-023 AC4: records a stopped run; the job is unchanged
            JobSuperseded s => state with { Status = JobStatus.Cancelled, CompletedAt = at, SupersededBy = s.By, Reason = $"superseded: {s.By}" },
            _ => null,
        };
        return next is null ? state : next with { UpdatedTimestamp = e.Timestamp };
    }

    private static bool IsRunOf(JobState state, Guid node) => state.Status == JobStatus.Running && state.Node == node;
}

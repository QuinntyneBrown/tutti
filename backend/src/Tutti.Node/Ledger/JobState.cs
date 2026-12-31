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
    IReadOnlyList<Jobs.OutputError>? OutputErrors = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ArtifactInfo>? Artifacts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? OutputFromSummary = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReviewViolation? ReviewViolation = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<JobCheckResult>? Checks = null);

/// <summary>A message sent by the owner to a running job (L2-340).</summary>
public sealed record JobMessage(Guid MessageId, string Text, DateTimeOffset SentAt, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? HandledAt = null)
{
    public const string Waiting = "waiting";
    public const string Delivered = "delivered";
    public const string TooLate = "too-late";
}

/// <summary>A job's state: a pure function of its ledger events (L2-016).</summary>
public sealed record JobState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Finding[]? Findings { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Finding[]? Repairs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Evaluation? Evaluation { get; init; }
    public string Lifecycle => Status.IsTerminal() ? "Done" : "Working";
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
    public DateTimeOffset? CancelRequestedAt { get; init; }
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

    /// <summary>The name of the computer that holds the job (L2-080): set only on <c>GET /api/jobs/{id}</c>'s answer, like <see cref="Waiting"/>.</summary>
    public string? NodeName { get; init; }

    /// <summary>The GitHub repository the job works on, as <c>owner/name</c> (L2-308): set only on the owner's <c>GET /api/jobs/{id}</c> answer.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TargetRepository { get; init; }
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
    /// <summary>Why the job failed, from <see cref="FailureCauses"/> (L2-269).</summary>
    public string? Cause { get; init; }

    /// <summary>How long the computers that ran this job slept during its attempts (L2-280).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long SleptMs { get; init; }
    /// <summary>When a queued job may start its next attempt (L2-270); null when it may start now.</summary>
    public DateTimeOffset? NotBefore { get; init; }
    /// <summary>Whether the job waits because its workflow run reached a limit (L2-282).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OnHold { get; init; }
    /// <summary>How the previous attempt ended (L2-270).</summary>
    public FailedAttempt? LastAttempt { get; init; }

    /// <summary>The run before the job's last return to the queue: that computer may still have its checkout (L2-274).</summary>
    public PreviousRun? PreviousRun { get; init; }
    public long? RetryTimestamp { get; init; }

    /// <summary>What the agent of the current or last run reports: its session, activity and usage (L2-272).</summary>
    public Agents.AgentRun? Run { get; init; }

    /// <summary>Whether every workflow prerequisite in <see cref="JobDraft.DependsOnWorkflows"/> has succeeded (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WorkflowDependenciesMet { get; init; }

    /// <summary>Summaries of succeeded workflow prerequisites, carried by <see cref="JobWorkflowDependenciesMet"/> (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<WorkflowDependencyResult>? WorkflowResults { get; init; }

    /// <summary>Resolved prerequisites (<c>Runs after</c>), populated on the owner's <c>GET /api/jobs/{id}</c> response (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Workflows.ChainLink>? RunsAfter { get; init; }

    /// <summary>Resolved waiting jobs and workflows (<c>Waiting on it</c>), populated on the owner's <c>GET /api/jobs/{id}</c> response (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Workflows.ChainLink>? WaitingOnIt { get; init; }

    /// <summary>Owner messages sent to steer a running job (L2-340).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<JobMessage>? Messages { get; init; }

    /// <summary>Whether the job is still waiting for its next attempt.</summary>
    public bool WaitsUntil(DateTimeOffset now) => NotBefore is { } at && at > now;
}

/// <summary>Where a job ran before it went back to the queue, and why it did.</summary>
public sealed record PreviousRun(Guid Node, string Reason);

/// <summary>
/// A job's callback as every computer shows it (L2-073): the address, <see cref="State"/> (<c>waiting</c>, <c>sent</c>,
/// <c>retrying</c> or <c>failed</c>), each attempt, how many tries are made, and when the next is due while it is
/// retrying (L2-074). Never the secret.
/// </summary>
public sealed record JobCallback(string Url, string State, IReadOnlyList<JobCallbackAttempt> Attempts, int MaxAttempts, DateTimeOffset? NextAt = null)
{
    public const string Waiting = "waiting";
    public const string Sent = "sent";
    public const string Retrying = "retrying";
    public const string Failed = "failed";

    /// <summary>How many tries a callback gets before it fails (L2-074).</summary>
    public const int Tries = 5;

    /// <summary>The wait after each failed try before the next: 30 s, 1 min, 2 min and 4 min (L2-074).</summary>
    public static readonly IReadOnlyList<TimeSpan> Delays =
        [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4)];

    /// <summary>When the try after <paramref name="attempts"/> tries is due, counted from the last one; null after the last.</summary>
    public static DateTimeOffset? NextAfter(IReadOnlyList<JobCallbackAttempt> attempts) =>
        attempts.Count is > 0 and var n && n - 1 < Delays.Count ? attempts[^1].At + Delays[n - 1] : null;
}

/// <summary>
/// One try: when, the result in words ("200 OK in 184 ms"), the HTTP status, how long it took, whether a 2xx came back,
/// whether it was sent at all, and whether the owner asked for it with Send callback again (L2-074).
/// </summary>
public sealed record JobCallbackAttempt(DateTimeOffset At, string Result, int? Status, int? Ms, bool Delivered, bool Sent, bool Manual = false);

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
    /// L2-255: an explicit trigger matches one terminal outcome, excluding cancellation.
    /// L2-032: Cancelled with <c>dependency-failed: &lt;id&gt;</c> when a dependency is Failed or Cancelled (the earliest
    /// such change), Queued when every dependency is Succeeded (at the latest success), otherwise still undecided.
    /// </summary>
    public static DependencyOutcome? Of(JobDraft draft, Func<Guid, JobState?> lookup) =>
        Of(new JobState { Draft = draft }, lookup);

    public static DependencyOutcome? Of(JobState job, Func<Guid, JobState?> lookup)
    {
        var draft = job.Draft;
        if (draft.DependencyTrigger is { } trigger)
        {
            var id = draft.DependsOn.Single();
            var source = lookup(id);
            if (source is null || !source.Status.IsTerminal()) return null;
            var matches = source.Status switch
            {
                JobStatus.Succeeded => trigger is DependencyTrigger.Success or DependencyTrigger.Either,
                JobStatus.Failed => trigger is DependencyTrigger.Failure or DependencyTrigger.Either,
                _ => false,
            };
            return matches ? new(JobStatus.Queued, null, source.UpdatedTimestamp)
                : new(JobStatus.Cancelled, $"Follow-up skipped because job {id} ended as {source.Status}.", source.UpdatedTimestamp);
        }
        var states = draft.DependsOn.Select(id => (Id: id, State: lookup(id))).ToList();
        var holdOnFailure = draft.DedupKey?.StartsWith("workflow:", StringComparison.Ordinal) == true;
        var failed = states.Where(d => d.State?.Status == JobStatus.Cancelled || (!holdOnFailure && d.State?.Status == JobStatus.Failed))
            .OrderBy(d => d.State!.UpdatedTimestamp).ThenBy(d => d.Id).FirstOrDefault();
        if (failed.State is not null) return new(JobStatus.Cancelled, $"dependency-failed: {failed.Id}", failed.State.UpdatedTimestamp);
        if (draft.DependsOnWorkflows is { Count: > 0 } && !job.WorkflowDependenciesMet) return null;
        if (states.Count > 0 && states.All(d => d.State?.Status == JobStatus.Succeeded))
            return new(JobStatus.Queued, null, Math.Max(job.UpdatedTimestamp, states.Max(d => d.State!.UpdatedTimestamp)));
        if (states.Count == 0 && draft.DependsOnWorkflows is { Count: > 0 } && job.WorkflowDependenciesMet)
            return new(JobStatus.Queued, null, job.UpdatedTimestamp);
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
    public static JobState? Reduce(IEnumerable<LedgerEvent> events, Func<JobState, DependencyOutcome?>? dependencies = null,
        Action<JobState, JobState>? onRunEnded = null)
    {
        JobState? state = null;
        foreach (var e in events.DistinctBy(e => (e.Origin, e.Sequence)).Order(EventOrder.Instance))
        {
            if (dependencies is not null && state is { Status: JobStatus.Blocked } && dependencies(state) is { } early && early.Timestamp < e.Timestamp)
                state = Unblock(state, early);
            var before = state;
            state = Apply(state, e);
            if (before is { Status: JobStatus.Running, StartedAt: not null } && state is { Status: not JobStatus.Running })
                onRunEnded?.Invoke(before, state);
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
                Status = created.Draft.DependsOn.Count > 0 || created.Draft.DependsOnWorkflows is { Count: > 0 } ? JobStatus.Blocked : JobStatus.Queued,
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
                attempted.Delivered, attempted.Sent, attempted.Manual);
            IReadOnlyList<JobCallbackAttempt> attempts = [.. callback.Attempts, attempt];
            // L2-074: the next try's time follows from this one's, so every computer shows the same plan.
            var nextTry = attempted.State == JobCallback.Retrying ? JobCallback.NextAfter(attempts) : null;
            return state with
            {
                Callback = callback with { State = attempted.State, Attempts = attempts, NextAt = nextTry },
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

        // L2-340: messages sent after a job finished are recorded as too-late and start nothing.
        if (e is JobMessageSent sent)
        {
            if (state is null) return state;
            if (state.Messages?.Any(m => m.MessageId == sent.MessageId) == true) return state;
            var status = state.Status.IsTerminal() ? JobMessage.TooLate : JobMessage.Waiting;
            var sentAt = HybridTimestamp.ToDateTime(e.Timestamp);
            var item = new JobMessage(sent.MessageId, sent.Text, sentAt, status, status == JobMessage.TooLate ? sentAt : null);
            return state with
            {
                Messages = [.. state.Messages ?? [], item],
                UpdatedTimestamp = Math.Max(state.UpdatedTimestamp, e.Timestamp),
            };
        }

        if (e is JobMessageHandled handled)
        {
            if (state?.Messages is not { Count: > 0 } existing) return state;
            var idx = -1;
            for (var i = 0; i < existing.Count; i++)
                if (existing[i].MessageId == handled.MessageId && existing[i].Status == JobMessage.Waiting) { idx = i; break; }
            if (idx < 0) return state;
            var updated = existing.ToList();
            updated[idx] = updated[idx] with { Status = handled.Status, HandledAt = HybridTimestamp.ToDateTime(e.Timestamp) };
            return state with { Messages = updated, UpdatedTimestamp = Math.Max(state.UpdatedTimestamp, e.Timestamp) };
        }

        // Events that sort before creation cannot be applied; a terminal job never changes (AC2).
        if (state is null || state.Status.IsTerminal()) return state;

        var at = HybridTimestamp.ToDateTime(e.Timestamp);
        var next = e switch
        {
            JobWorkflowDependenciesMet met when state.Status == JobStatus.Blocked && !state.WorkflowDependenciesMet
                && met.Origin == state.CreatedBy && state.Draft.DependsOnWorkflows is { Count: > 0 } expected
                && met.Workflows.Select(w => w.RunId).SequenceEqual(expected)
                && met.Workflows.All(w => w.Status is "Succeeded" or Workflows.WorkflowStore.WithGaps) => state with
            {
                WorkflowDependenciesMet = true,
                WorkflowResults = met.Workflows,
                Status = state.Draft.DependsOn.Count == 0 ? JobStatus.Queued : JobStatus.Blocked,
            },
            JobClaimed c when state.Status == JobStatus.Queued && !state.OnHold
                && (c.RetryTimestamp is null || c.RetryTimestamp == (state.RetryTimestamp ?? 0))
                && (state.NotBefore is not { } due || at.ToUnixTimeMilliseconds() >= due.ToUnixTimeMilliseconds()) =>
                state with { Status = JobStatus.Running, Node = c.Node, StartedAt = null, LastHeartbeatAt = at, NotBefore = null, OnHold = false, Run = null },
            JobStarted s when IsRunOf(state, s.Node) => state with { StartedAt = at, LastHeartbeatAt = at },
            JobHeartbeat h when IsRunOf(state, h.Node) => state with { LastHeartbeatAt = at, SleptMs = state.SleptMs + h.SleptMs, Run = h.Run ?? state.Run },
            JobCompleted c when IsRunOf(state, c.Node) => state with
            {
                Status = c.Outcome == JobOutcome.Succeeded ? JobStatus.Succeeded : JobStatus.Failed,
                AttemptCount = c.Outcome == JobOutcome.Failed ? state.AttemptCount + 1 : state.AttemptCount,
                CompletedAt = at,
                Cause = c.Cause, Findings = c.Findings,
                Run = c.Run ?? state.Run,
                Result = new JobResult(c.Summary, c.ExitCode, c.Branch, c.HeadCommit, c.Output, c.OutputErrors, c.Artifacts, c.OutputFromSummary, c.ReviewViolation, c.Checks),
                Messages = ExpireMessages(state.Messages, at),
            },
            JobCancelRequested r when state.Status is JobStatus.Blocked or JobStatus.Queued =>
                state with { Status = JobStatus.Cancelled, CancelRequested = true, CompletedAt = at, Reason = "cancelled", CancelledBy = state.CancelledBy ?? r.Client, Messages = ExpireMessages(state.Messages, at) },
            JobCancelRequested r => state with { CancelRequested = true, CancelRequestedAt = state.CancelRequestedAt ?? at, CancelledBy = state.CancelledBy ?? r.Client },
            JobCancelled c => state with { Status = JobStatus.Cancelled, CompletedAt = at, Reason = c.Reason ?? "cancelled", Messages = ExpireMessages(state.Messages, at) },
            JobRequeued { Hold: { } hold } => state.Status is JobStatus.Blocked or JobStatus.Queued ? state with { OnHold = hold } : null,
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
                NotBefore = r.NotBefore,
                Repairs = Ledger.Evaluation.Record(state, r),
                RetryTimestamp = r.Timestamp, Findings = r.Findings ?? state.Findings,
                LastAttempt = r.Attempt is null
                    ? state.LastAttempt
                    : r.Attempt.Node is null && r.Node != Guid.Empty
                        ? r.Attempt with { Node = r.Node }
                        : r.Attempt,
                PreviousRun = new(r.Node, r.Reason ?? "requeued"),
                Run = r.Run ?? state.Run,
            },
            JobSuperseded { Node: not null } => null, // L2-023 AC4: records a stopped run; the job is unchanged
            JobSuperseded s => state with { Status = JobStatus.Cancelled, CompletedAt = at, SupersededBy = s.By, Reason = $"superseded: {s.By}" },
            _ => null,
        };
        return next is null ? state : next with { UpdatedTimestamp = e.Timestamp };
    }

    private static bool IsRunOf(JobState state, Guid node) => state.Status == JobStatus.Running && state.Node == node;

    private static IReadOnlyList<JobMessage>? ExpireMessages(IReadOnlyList<JobMessage>? messages, DateTimeOffset at)
    {
        if (messages is null || !messages.Any(m => m.Status == JobMessage.Waiting)) return messages;
        return messages.Select(m => m.Status == JobMessage.Waiting ? m with { Status = JobMessage.TooLate, HandledAt = at } : m).ToArray();
    }
}

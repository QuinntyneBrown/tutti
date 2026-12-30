using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Node.Observability;
using Tutti.Node.Settings;
using Tutti.Node.Storage;
using Tutti.Node.Worker;
using Tutti.Node.Workflows;

namespace Tutti.Node.Telemetry;

/// <summary>
/// Periodically captures queue, current job, workflow, agent, progress, timing, last result and command
/// snapshots for APIDs 13–20 (L2-240), preserving the last completed result while idle.
/// </summary>
public sealed class WorkSource(
    TelemetryOptions options,
    TimeProvider clock,
    ILogger<WorkSource> logger,
    CurrentNode currentNode,
    LedgerStore store,
    NodeDatabase database,
    Security.Redactor redactor,
    JobWorker worker,
    WorkflowStore workflows,
    AgentRegistry agents,
    NodeSettingsStore settings,
    NodeMetrics metrics,
    CommandSlot commandSlot) : SampleSource(options, clock, 250, logger)
{
    sealed record Attempt(JobState Job, string? Id, long? ClaimedMs, long QueuedMs, WorkflowRun? Run,
        long? DependencyWaitMs, long? DispatchDelayMs, long? RecoveryMs);

    static long? Duration(long? end, long? start) => end >= start ? end - start : null;

    long? PrerequisitesReady(JobState job, IEnumerable<LedgerEvent> events)
    {
        var ready = job.CreatedAt.ToUnixTimeMilliseconds();
        foreach (var id in job.Draft.DependsOn)
        {
            if (store.GetJob(id)?.CompletedAt is not { } completed) return null;
            ready = Math.Max(ready, completed.ToUnixTimeMilliseconds());
        }
        if (job.Draft.DependsOnWorkflows is { Count: > 0 })
        {
            if (events.OfType<JobWorkflowDependenciesMet>().FirstOrDefault() is not { } met) return null;
            ready = Math.Max(ready, met.At.ToUnixTimeMilliseconds());
        }
        return ready;
    }
    readonly Dictionary<string, int> counts = [];
    Attempt[] running = [];
    Attempt? last;
    long? oldestQueuedMs;
    IReadOnlyList<WorkflowSummary> recentWorkflows = [];
    long? refreshed;
    int dirty = 1;
    uint index;

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        void Invalidate(JobState _) => Interlocked.Exchange(ref dirty, 1);
        if (Options.Destination == null) return;
        store.JobChanged += Invalidate;
        try { await base.ExecuteAsync(token); }
        finally { store.JobChanged -= Invalidate; }
    }

    Attempt? Load(Guid id)
    {
        var job = store.GetJob(id);
        if (job == null || job.Draft.LocalOnly || job.Node != currentNode.Identity?.NodeId) return null;
        var events = store.EventsFor(id);
        var claim = events.OfType<JobClaimed>().LastOrDefault(e => e.Node == job.Node);
        var queued = events.OfType<JobRequeued>().LastOrDefault(e => e.Hold is null && e.Timestamp <= claim?.Timestamp);
        var release = events.OfType<JobRequeued>().LastOrDefault(e => e.Hold == false && e.Timestamp <= claim?.Timestamp);
        var ready = PrerequisitesReady(job, events);
        var claimed = claim?.At.ToUnixTimeMilliseconds();
        var eligible = new[] { ready, queued?.At.ToUnixTimeMilliseconds(), queued?.NotBefore?.ToUnixTimeMilliseconds(),
            release?.At.ToUnixTimeMilliseconds() }.Max();
        using var connection = database.Open();
        using var query = connection.CreateCommand();
        query.CommandText = """
            SELECT id FROM workflow_runs WHERE EXISTS (
                SELECT 1 FROM json_each(jobs) WHERE json_extract(value,'$.jobId') = $id
            )
            UNION ALL
            SELECT run_id FROM workflow_generators WHERE EXISTS (
                SELECT 1 FROM json_each(tasks) WHERE json_extract(value,'$.jobId') = $id
            ) LIMIT 1
            """;
        query.Parameters.AddWithValue("$id", id.ToString());
        return new(job, claim == null ? null : $"{claim.Origin:N}-{claim.Sequence}",
            claimed, (queued?.At ?? job.CreatedAt).ToUnixTimeMilliseconds(),
            Guid.TryParse(query.ExecuteScalar() as string, out var run) ? workflows.Get(run) : null,
            ready <= claimed ? Duration(ready, job.CreatedAt.ToUnixTimeMilliseconds()) : null,
            ready.HasValue ? Duration(claimed, eligible) : null,
            Duration(job.StartedAt?.ToUnixTimeMilliseconds(), queued?.At.ToUnixTimeMilliseconds()));
    }

    void Refresh()
    {
        using var connection = database.Open();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT status, COUNT(*) FROM jobs GROUP BY status";
        counts.Clear();
        using (var reader = query.ExecuteReader())
            while (reader.Read()) counts[reader.GetString(0)] = reader.GetInt32(1);
        query.CommandText = "SELECT MIN(created_hlc) FROM jobs WHERE status='Queued'";
        oldestQueuedMs = query.ExecuteScalar() is long hlc ? HybridTimestamp.Milliseconds(hlc) : null;
        var identity = currentNode.Identity ?? throw new InvalidOperationException("Node storage unavailable");
        query.Parameters.AddWithValue("$node", identity.NodeId.ToString());
        query.CommandText = "SELECT job_id FROM jobs WHERE status='Running' AND node_id=$node ORDER BY job_id";
        var ids = new List<Guid>();
        using (var reader = query.ExecuteReader())
            while (reader.Read()) ids.Add(reader.GetGuid(0));
        running = ids.Select(Load).OfType<Attempt>().Where(a => a.Job.Status == JobStatus.Running).ToArray();
        query.CommandText = """
            SELECT job_id FROM jobs WHERE node_id=$node AND status IN ('Succeeded','Failed','Cancelled')
            ORDER BY json_extract(state,'$.completedAt') DESC, updated_hlc DESC LIMIT 1
            """;
        var completed = Guid.TryParse(query.ExecuteScalar() as string, out var id) ? Load(id) : null;
        last = completed?.Job.Status.IsTerminal() == true ? completed : null;
        recentWorkflows = workflows.Recent();
        refreshed = Clock.GetTimestamp();
    }

    string? Safe(string? value, int limit = 96)
    {
        if (value == null) return null;
        var text = redactor.Redact(value);
        // Bound escaped JSON as non-ASCII characters can expand on the wire.
        if (text.Length > limit) text = text[..limit];
        while (System.Text.Json.JsonEncodedText.Encode(text).EncodedUtf8Bytes.Length > limit)
            text = text[..(text.Length * 3 / 4)];
        return text;
    }

    string? Repository(string? url)
    {
        if (url == null) return null;
        if (url.StartsWith("git@", StringComparison.Ordinal)) url = "ssh://" + url.Replace(':', '/');
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return null;
        return Safe(new UriBuilder(uri) { UserName = "", Password = "", Query = "", Fragment = "" }
            .Uri.GetLeftPart(UriPartial.Path), 192);
    }

    public override IReadOnlyDictionary<int, Sample> Capture()
    {
        if (Interlocked.Exchange(ref dirty, 0) != 0 || refreshed == null ||
            Clock.GetElapsedTime(refreshed.Value).TotalSeconds >= 5 || Options.Destination == null)
        {
            refreshed = null; // A failed query must retry before publishing any partial state.
            Refresh();
        }
        var now = Clock.GetUtcNow();
        var nowMs = now.ToUnixTimeMilliseconds();
        Sample Read(object data) => new(nowMs, 3000, data);

        var active = running.Length == 0 ? null : running[index % running.Length];
        var activeJob = active?.Job;
        var activity = activeJob == null ? null : worker.ActivityFor(activeJob.JobId);
        var lastFinished = last?.Job;
        var succeeded = counts.GetValueOrDefault("Succeeded");
        var failed = counts.GetValueOrDefault("Failed");
        var cancelled = counts.GetValueOrDefault("Cancelled");

        // APID 13: Queue
        var apid13 = new
        {
            total = counts.Values.Sum(),
            blocked = counts.GetValueOrDefault("Blocked"),
            queued = counts.GetValueOrDefault("Queued"),
            running = counts.GetValueOrDefault("Running"),
            succeeded,
            failed,
            cancelled,
            localRunning = worker.RunningCount,
            localClaiming = worker.ClaimingCount,
            claimConflicts = metrics.ClaimConflicts,
            oldestQueuedMs,
        };

        // APID 14: Current Job
        var apid14 = new
        {
            active = activeJob is not null,
            jobId = activeJob?.JobId,
            attemptId = active?.Id,
            attempt = activeJob is not null ? activeJob.AttemptCount + 1 : (int?)null,
            maxAttempts = activeJob?.Draft.MaxAttempts,
            title = Safe(activeJob?.Draft.Title),
            priority = activeJob?.Draft.Priority.ToString(),
            status = activeJob?.Status.ToString(),
            repository = Repository(activeJob?.Draft.Repository?.Url),
            branch = Safe(activeJob?.Result?.Branch),
            targetRef = Safe(activeJob?.Draft.Repository?.Ref),
            cancelRequested = activeJob?.CancelRequested ?? false,
            clientName = Safe(activeJob?.Client?.Name),
            retryOf = activeJob?.RetryOf,
        };

        // APID 15: Workflow
        var activeWf = active?.Run;
        var card = activeWf?.Jobs.FirstOrDefault(c => c.JobId == activeJob?.JobId);
        var batch = activeWf?.TaskLists?.FirstOrDefault(b => b.Jobs.Any(t => t.JobId == activeJob?.JobId));
        var apid15 = new
        {
            totalRuns = recentWorkflows.Count,
            activeRuns = recentWorkflows.Count(w => w.Status is "Running" or "Queued"),
            reviewRuns = recentWorkflows.Count(w => w.Status == "Needs review"),
            failedRuns = recentWorkflows.Count(w => w.Status == "Failed"),
            activeWorkflowId = activeWf?.Id,
            activeWorkflowTitle = Safe(activeWf?.Definition.Title),
            cardId = card?.CardId ?? batch?.CardId,
            parentJobId = batch?.ParentId,
            taskStage = batch?.Stage,
            activeWorkflowStatus = activeWf?.Status,
            activeWorkflowJobCount = activeWf?.Count,
        };

        // APID 16: Agent
        var statuses = agents.Statuses;
        var installed = statuses.Where(s => s.Installed).ToArray();
        var activeAgentName = activity?.Agent;
        var activeModel = activity?.Run?.Model ?? (activeAgentName is not null ? settings.Current.AgentOf(activeAgentName)?.DefaultModel : null);
        var degradedAgent = statuses.FirstOrDefault(s => !s.Installed && (s.Reason != "not-found" || agents.IsConfigured(s.Name)));
        var apid16 = new
        {
            installedCount = installed.Length,
            profileCount = statuses.Count,
            healthy = installed.Length > 0 && degradedAgent is null,
            activeAgent = activeAgentName,
            activeModel = Safe(activeModel),
            degradedReason = Safe(degradedAgent?.Reason),
        };

        // APID 17: Progress
        var outputLines = activity?.Lines ?? 0;
        var outputBytes = activity?.Bytes ?? 0;
        var lastOutputAgeMs = nowMs - activity?.LastOutputMs;
        var lastHbAgeMs = activeJob?.LastHeartbeatAt is DateTimeOffset hb
            ? Math.Max(0L, nowMs - hb.ToUnixTimeMilliseconds()) : (long?)null;
        var apid17 = new
        {
            active = activeJob is not null,
            jobId = activeJob?.JobId,
            attemptId = active?.Id,
            stage = activity?.Stage ?? (activeJob == null ? "Idle" : activeJob.StartedAt == null ? "Preparing" : "Running"),
            activeTask = Safe(activeJob?.Draft.Title),
            outputLines,
            outputBytes,
            lastOutputAgeMs,
            lastHeartbeatAgeMs = lastHbAgeMs,
        };

        // APID 18: Timing
        var (_, completedRuns, durationSumSec) = metrics.Durations();
        var timed = active ?? last;
        long? queueDelayMs = timed?.ClaimedMs - timed?.QueuedMs;
        int? finalAttempt = lastFinished == null ? null : Math.Max(1, lastFinished.AttemptCount +
            (lastFinished.Status == JobStatus.Failed ? 0 : 1));
        long? elapsedMs = activeJob?.StartedAt is DateTimeOffset runStart
            ? Math.Max(0L, (long)(now - runStart).TotalMilliseconds) : null;
        long? lastDurationMs = lastFinished?.CompletedAt?.ToUnixTimeMilliseconds()
            - (lastFinished?.StartedAt?.ToUnixTimeMilliseconds() ?? last?.ClaimedMs);
        double? avgDurationMs = completedRuns > 0 ? Math.Round(durationSumSec / completedRuns * 1000.0, 1) : null;

        var apid18 = new
        {
            active = activeJob is not null,
            jobId = timed?.Job.JobId,
            attemptId = timed?.Id,
            queuedMs = timed?.QueuedMs,
            claimedMs = timed?.ClaimedMs,
            dependencyWaitMs = timed?.DependencyWaitMs,
            dispatchDelayMs = timed?.DispatchDelayMs,
            preparationMs = Duration(timed?.Job.StartedAt?.ToUnixTimeMilliseconds(), timed?.ClaimedMs),
            recoveryMs = timed?.RecoveryMs,
            queueDelayMs,
            elapsedMs,
            retries = activeJob?.AttemptCount ?? (finalAttempt - 1) ?? 0,
            lastDurationMs,
            completedCount = completedRuns,
            avgDurationMs,
            createdMs = activeJob?.CreatedAt.ToUnixTimeMilliseconds(),
            startedMs = activeJob?.StartedAt?.ToUnixTimeMilliseconds(),
        };

        // APID 19: Result (preserved while idle!)
        var artifacts = lastFinished?.Result?.Artifacts ?? [];
        var apid19 = new
        {
            hasResult = lastFinished is not null,
            jobId = lastFinished?.JobId,
            attempt = finalAttempt,
            attemptId = last?.Id,
            artifactId = artifacts.Count == 0 ? (Guid?)null : artifacts[(int)(index % artifacts.Count)].Id,
            artifactBytes = artifacts.Sum(a => (long)a.Size),
            outcome = lastFinished?.Status.ToString(),
            exitCode = lastFinished?.Result?.ExitCode,
            finalDurationMs = lastDurationMs,
            completedMs = lastFinished?.CompletedAt?.ToUnixTimeMilliseconds(),
            branch = Safe(lastFinished?.Result?.Branch),
            headCommit = Safe(lastFinished?.Result?.HeadCommit),
            artifactCount = artifacts.Count,
            artifacts = artifacts.Take(6).Select(a => Safe(a.Name, 48)).ToArray(),
            reason = Safe(lastFinished?.Reason),
            succeededTotal = succeeded,
            failedTotal = failed,
            cancelledTotal = cancelled,
        };

        index++;

        // APID 20: Command slot state
        var cmd = commandSlot.Current;
        var apid20 = new
        {
            hasCommand = cmd is not null,
            id = cmd?.Id,
            command = cmd?.Command,
            status = cmd?.Status,
            acceptedMs = cmd?.AcceptedMs,
            finishedMs = cmd?.FinishedMs,
            active = cmd is { FinishedMs: null },
            durationMs = cmd is null ? (long?)null
                : Math.Max(0L, (cmd.FinishedMs ?? nowMs) - cmd.AcceptedMs),
        };

        return new Dictionary<int, Sample>
        {
            [13] = Read(apid13),
            [14] = Read(apid14),
            [15] = Read(apid15),
            [16] = Read(apid16),
            [17] = Read(apid17),
            [18] = Read(apid18),
            [19] = Read(apid19),
            [20] = Read(apid20),
        };
    }
}

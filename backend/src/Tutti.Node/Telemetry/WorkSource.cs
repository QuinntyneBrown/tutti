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
    JobQueries queries,
    JobWorker worker,
    WorkflowStore workflows,
    AgentRegistry agents,
    NodeSettingsStore settings,
    OutputLog outputLog,
    NodeMetrics metrics,
    CommandSlot commandSlot) : SampleSource(options, clock, 250, logger)
{
    public override IReadOnlyDictionary<int, Sample> Capture()
    {
        var now = Clock.GetUtcNow();
        var nowMs = now.ToUnixTimeMilliseconds();
        Sample Read(object data) => new(nowMs, 3000, data);

        var selfId = currentNode.Identity?.NodeId;

        // Read recent jobs across statuses safely (before storage starts, return empty)
        IReadOnlyList<JobSummary> allJobs = [];
        if (selfId is not null)
        {
            try { allJobs = queries.List(new JobQuery(Limit: JobQueries.MaxLimit)).Items; }
            catch { allJobs = []; }
        }

        int blocked = 0, queued = 0, running = 0, succeeded = 0, failed = 0, cancelled = 0;
        long? oldestQueuedMs = null;
        foreach (var j in allJobs)
        {
            switch (j.Status)
            {
                case JobStatus.Blocked: blocked++; break;
                case JobStatus.Queued:
                    queued++;
                    var createdMs = j.CreatedAt.ToUnixTimeMilliseconds();
                    oldestQueuedMs = oldestQueuedMs is null ? createdMs : Math.Min(oldestQueuedMs.Value, createdMs);
                    break;
                case JobStatus.Running: running++; break;
                case JobStatus.Succeeded: succeeded++; break;
                case JobStatus.Failed: failed++; break;
                case JobStatus.Cancelled: cancelled++; break;
            }
        }

        // Current active job owned by this node (prefer worker's running IDs, else ledger Running owned by self)
        JobState? activeJob = null;
        if (selfId is not null)
        {
            foreach (var id in worker.RunningJobIds)
            {
                activeJob = store.GetJob(id);
                if (activeJob is not null) break;
            }
            if (activeJob is null)
            {
                var runningSummary = allJobs.FirstOrDefault(j => j.Status == JobStatus.Running && j.Node == selfId);
                if (runningSummary is not null) activeJob = store.GetJob(runningSummary.JobId);
            }
        }

        // Most recently completed job owned by this node (preserved while idle!)
        JobState? lastFinished = null;
        if (selfId is not null)
        {
            var doneSummary = allJobs
                .Where(j => j.Status.IsTerminal() && j.Node == selfId)
                .OrderByDescending(j => j.CompletedAt ?? j.CreatedAt)
                .FirstOrDefault();
            if (doneSummary is not null) lastFinished = store.GetJob(doneSummary.JobId);
        }

        // APID 13: Queue
        var apid13 = new
        {
            total = allJobs.Count,
            blocked,
            queued,
            running,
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
            attempt = activeJob is not null ? activeJob.AttemptCount + 1 : (int?)null,
            maxAttempts = activeJob?.Draft.MaxAttempts,
            title = activeJob?.Draft.Title,
            kind = activeJob?.Draft.Kind.ToString(),
            priority = activeJob?.Draft.Priority.ToString(),
            status = activeJob?.Status.ToString(),
            repository = activeJob?.Draft.Repository?.Url,
            branch = activeJob?.Result?.Branch,
            targetRef = activeJob?.Draft.Repository?.Ref,
            cancelRequested = activeJob?.CancelRequested ?? false,
            clientName = activeJob?.Client?.Name,
            retryOf = activeJob?.RetryOf,
        };

        // APID 15: Workflow
        IReadOnlyList<WorkflowSummary> recentWorkflows = [];
        if (selfId is not null)
        {
            try { recentWorkflows = workflows.Recent(); }
            catch { recentWorkflows = []; }
        }
        var activeWf = recentWorkflows.FirstOrDefault(w => w.Status is "Running" or "Queued" or "Needs review");
        var apid15 = new
        {
            totalRuns = recentWorkflows.Count,
            activeRuns = recentWorkflows.Count(w => w.Status is "Running" or "Queued"),
            reviewRuns = recentWorkflows.Count(w => w.Status == "Needs review"),
            failedRuns = recentWorkflows.Count(w => w.Status == "Failed"),
            activeWorkflowId = activeWf?.Id,
            activeWorkflowTitle = activeWf?.Title,
            activeWorkflowStatus = activeWf?.Status,
            activeWorkflowJobCount = activeWf?.Count,
        };

        // APID 16: Agent
        var statuses = agents.Statuses;
        var installed = statuses.Where(s => s.Installed).ToArray();
        var primaryAgent = installed.FirstOrDefault();
        var requiredAgent = activeJob?.Draft.RequiredCapabilities
            .FirstOrDefault(c => c.StartsWith("agent:", StringComparison.OrdinalIgnoreCase))?["agent:".Length..];
        var activeAgentName = requiredAgent ?? primaryAgent?.Name;
        var activeModel = activeAgentName is not null ? settings.Current.AgentOf(activeAgentName)?.DefaultModel : null;
        var degradedAgent = statuses.FirstOrDefault(s => !s.Installed && (s.Reason != "not-found" || agents.IsConfigured(s.Name)));
        var apid16 = new
        {
            installedCount = installed.Length,
            profileCount = statuses.Count,
            healthy = installed.Length > 0 && degradedAgent is null,
            activeAgent = activeAgentName,
            activeModel,
            degradedReason = degradedAgent?.Reason,
        };

        // APID 17: Progress
        int outputLines = 0;
        long outputBytes = 0;
        long? lastOutputAgeMs = null;
        if (activeJob is not null)
        {
            try
            {
                var lines = outputLog.Read(activeJob.JobId);
                outputLines = lines.Count;
                var path = outputLog.PathFor(activeJob.JobId);
                if (File.Exists(path)) outputBytes = new FileInfo(path).Length;
                if (lines.Count > 0)
                    lastOutputAgeMs = Math.Max(0L, nowMs - lines[^1].At.ToUnixTimeMilliseconds());
            }
            catch { }
        }
        var lastHbAgeMs = activeJob?.LastHeartbeatAt is DateTimeOffset hb
            ? Math.Max(0L, nowMs - hb.ToUnixTimeMilliseconds()) : (long?)null;
        var apid17 = new
        {
            active = activeJob is not null,
            jobId = activeJob?.JobId,
            stage = activeJob?.Draft.Kind.ToString(),
            activeTask = activeJob?.Draft.Title,
            outputLines,
            outputBytes,
            lastOutputAgeMs,
            lastHeartbeatAgeMs = lastHbAgeMs,
        };

        // APID 18: Timing
        var (_, completedRuns, durationSumSec) = metrics.Durations();
        long? queueDelayMs = activeJob?.StartedAt is DateTimeOffset sAt
            ? Math.Max(0L, (long)(sAt - activeJob.CreatedAt).TotalMilliseconds)
            : (lastFinished?.StartedAt is DateTimeOffset lsAt
                ? Math.Max(0L, (long)(lsAt - lastFinished.CreatedAt).TotalMilliseconds) : null);
        long? elapsedMs = activeJob?.StartedAt is DateTimeOffset runStart
            ? Math.Max(0L, (long)(now - runStart).TotalMilliseconds) : null;
        long? lastDurationMs = lastFinished?.StartedAt is DateTimeOffset fStart && lastFinished.CompletedAt is DateTimeOffset fEnd
            ? Math.Max(0L, (long)(fEnd - fStart).TotalMilliseconds) : null;
        double? avgDurationMs = completedRuns > 0 ? Math.Round(durationSumSec / completedRuns * 1000.0, 1) : null;

        var apid18 = new
        {
            active = activeJob is not null,
            queueDelayMs,
            elapsedMs,
            retries = activeJob?.AttemptCount ?? lastFinished?.AttemptCount ?? 0,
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
            attempt = lastFinished is not null ? Math.Max(1, lastFinished.AttemptCount) : (int?)null,
            outcome = lastFinished?.Status.ToString(),
            exitCode = lastFinished?.Result?.ExitCode,
            finalDurationMs = lastDurationMs,
            completedMs = lastFinished?.CompletedAt?.ToUnixTimeMilliseconds(),
            branch = lastFinished?.Result?.Branch,
            headCommit = lastFinished?.Result?.HeadCommit,
            artifactCount = artifacts.Count,
            artifacts = artifacts.Take(6).Select(a => a.Name).ToArray(),
            reason = lastFinished?.Reason,
            succeededTotal = succeeded,
            failedTotal = failed,
            cancelledTotal = cancelled,
        };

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

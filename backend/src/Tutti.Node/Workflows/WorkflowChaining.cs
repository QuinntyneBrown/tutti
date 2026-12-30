using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>One prerequisite or waiting dependent link across jobs and whole workflows (L2-325).</summary>
public sealed record ChainLink(string Kind, Guid Id, string Title, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Direct = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Detail = null);

internal enum WaitDecision { Undecided, Succeeded, Failed }

internal sealed record WaitOutcome(WaitDecision Decision, string? Reason = null, WorkflowDependencyResult? Result = null);

/// <summary>
/// Evaluates whole-workflow completion, atomic single-release transitions, failure propagation, and prerequisite/waiter
/// reachability across all four job/workflow chaining combinations (L2-325).
/// </summary>
public sealed class WorkflowChaining(
    NodeDatabase database,
    WorkflowStore store,
    LedgerStore jobsStore,
    LocalLedger ledger,
    WorkflowSchedules schedules,
    WorkflowBudgets budgets,
    WorkflowTaskStore taskStore,
    WorkflowNotifications notifications,
    CurrentFactory factory,
    IRealtimeNotifier notifier,
    TimeProvider time)
{
    public const string InvalidDependency = "invalid-dependency";
    public const string LocalDependency = "local-dependency";

    internal Action? WakeScheduler { get; set; }

    public void Wake() => WakeScheduler?.Invoke();

    public bool TreeHasPendingWork(WorkflowRun run) =>
        run.HasPendingWork ||
        (run.SubRuns ?? []).Any(s => !s.Deferred && store.Get(s.RunId) is { } child && TreeHasPendingWork(child));

    internal WaitOutcome OutcomeOf(Guid runId)
    {
        if (store.Get(runId) is not { } run)
            return new(WaitDecision.Failed, $"dependency-failed: workflow:{runId}");
        if (TreeHasPendingWork(run))
            return new(WaitDecision.Undecided);
        if (run.Status is "Succeeded" or WorkflowStore.WithGaps)
            return new(WaitDecision.Succeeded, Result: new WorkflowDependencyResult(run.Id, run.Definition.Title, run.Status, store.TerminalJobs(run.Id)));
        if (run.Status == "Cancelled")
            return new(WaitDecision.Failed, $"dependency-failed: workflow:{run.Id}");
        // Failed workflows stay resumable; keep chained waiters blocked instead of cancelling them.
        return new(WaitDecision.Undecided);
    }

    public IReadOnlyList<WorkflowDependencyResult>? TryImmediateJobResults(IReadOnlyList<Guid> workflowIds)
    {
        var results = new List<WorkflowDependencyResult>(workflowIds.Count);
        foreach (var id in workflowIds)
        {
            var outcome = OutcomeOf(id);
            if (outcome.Decision != WaitDecision.Succeeded) return null;
            results.Add(outcome.Result!);
        }
        return results;
    }

    public bool TryImmediateWorkflowIncoming(IReadOnlyList<Guid> jobIds, IReadOnlyList<Guid> workflowIds, bool localOnly, out Guid[] incoming)
    {
        var jobs = new List<Guid>();
        foreach (var jobId in jobIds)
        {
            if (jobsStore.GetJob(jobId) is not { Status: JobStatus.Succeeded } job)
            {
                incoming = [];
                return false;
            }
            if (!job.Draft.LocalOnly || localOnly) jobs.Add(jobId);
        }
        foreach (var wfId in workflowIds)
        {
            var outcome = OutcomeOf(wfId);
            if (outcome.Decision != WaitDecision.Succeeded)
            {
                incoming = [];
                return false;
            }
            foreach (var tid in outcome.Result!.TerminalJobIds)
                if (jobsStore.GetJob(tid) is { Status: JobStatus.Succeeded } tj && (!tj.Draft.LocalOnly || localOnly))
                    jobs.Add(tid);
        }
        incoming = [.. jobs.Distinct().Take(JobDraftParser.MaxDependencies)];
        return true;
    }

    public SubmitResult? ValidateJobWaits(JobDraft draft, JobClient? client)
    {
        if (draft.DependsOnWorkflows is not { Count: > 0 } wfIds) return null;
        if (client is not null)
            return SubmitResult.Refuse(InvalidDependency, "Only the owner can wait on a workflow.");
        foreach (var wfId in wfIds)
        {
            if (store.Get(wfId) is not { } target)
                return SubmitResult.Refuse(JobSubmission.UnknownDependency, $"There is no workflow {wfId}.");
            if (target.ParentRunId is not null)
                return SubmitResult.Refuse(InvalidDependency, $"Workflow {wfId} is a nested step; choose its top-level workflow instead.");
            if (!TreeHasPendingWork(target) && target.Status is "Failed" or "Cancelled")
                return SubmitResult.Refuse(InvalidDependency, $"Cannot wait on “{target.Definition.Title}” because it has already {target.Status.ToLowerInvariant()}.");
            if (target.Definition.LocalOnly && !draft.LocalOnly)
                return SubmitResult.Refuse(LocalDependency, $"Workflow {wfId} stays on this computer.");
        }
        return null;
    }

    public void ValidateWorkflowWaits(WorkflowRequest request, WorkflowDefinition definition)
    {
        var rawCount = (request.DependsOn?.Length ?? 0) + (request.DependsOnWorkflows?.Length ?? 0);
        if (rawCount > JobDraftParser.MaxDependencies)
            throw new WorkflowException($"Choose at most {JobDraftParser.MaxDependencies} prerequisites.", code: InvalidDependency);
        var depJobs = (request.DependsOn ?? []).Distinct().ToArray();
        var depWorkflows = (request.DependsOnWorkflows ?? []).Distinct().ToArray();
        if (depJobs.Length == 0 && depWorkflows.Length == 0) return;

        foreach (var jobId in depJobs)
        {
            if (jobId == Guid.Empty)
                throw new WorkflowException("Choose a valid job ID.", code: InvalidDependency);
            if (jobsStore.GetJob(jobId) is not { } job)
                throw new WorkflowException($"There is no job {jobId}.", code: JobSubmission.UnknownDependency);
            if (job.Status is JobStatus.Failed or JobStatus.Cancelled)
                throw new WorkflowException($"Cannot wait on “{job.Draft.Title}” because it has already {job.Status.ToString().ToLowerInvariant()}.", code: InvalidDependency);
            if (job.Draft.LocalOnly && !definition.LocalOnly)
                throw new WorkflowException($"Job {jobId} stays on this computer.", code: LocalDependency);
        }

        foreach (var wfId in depWorkflows)
        {
            if (wfId == Guid.Empty)
                throw new WorkflowException("Choose a valid workflow run ID.", code: InvalidDependency);
            if (wfId == request.Id)
                throw new WorkflowException($"Workflow {request.Id} cannot wait on itself.", code: JobSubmission.DependencyCycle);
            if (store.Get(wfId) is not { } target)
                throw new WorkflowException($"There is no workflow {wfId}.", code: JobSubmission.UnknownDependency);
            if (target.ParentRunId is not null)
                throw new WorkflowException($"Workflow {wfId} is a nested step; choose its top-level workflow instead.", code: InvalidDependency);
            if (!TreeHasPendingWork(target) && target.Status is "Failed" or "Cancelled")
                throw new WorkflowException($"Cannot wait on “{target.Definition.Title}” because it has already {target.Status.ToLowerInvariant()}.", code: InvalidDependency);
            if (target.Definition.LocalOnly && !definition.LocalOnly)
                throw new WorkflowException($"Workflow {wfId} stays on this computer.", code: LocalDependency);
        }

        if (ReachesWorkflow(depJobs, depWorkflows, request.Id))
            throw new WorkflowException($"Workflow {request.Id} would wait on itself.", code: JobSubmission.DependencyCycle);
    }

    public static void SaveJobWaits(SqliteConnection connection, SqliteTransaction tx, Guid jobId, IReadOnlyList<Guid> workflowIds)
    {
        foreach (var wfId in workflowIds)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT OR IGNORE INTO workflow_job_waits (job_id, workflow_run_id) VALUES ($job, $run);";
            cmd.Parameters.AddWithValue("$job", jobId.ToString());
            cmd.Parameters.AddWithValue("$run", wfId.ToString());
            cmd.ExecuteNonQuery();
        }
    }

    public static void DeleteJobWaits(SqliteConnection connection, SqliteTransaction tx, Guid jobId)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM workflow_job_waits WHERE job_id = $job;";
        cmd.Parameters.AddWithValue("$job", jobId.ToString());
        cmd.ExecuteNonQuery();
    }

    public static void SaveWorkflowWaits(SqliteConnection connection, SqliteTransaction tx, Guid runId, IReadOnlyList<Guid> jobIds, IReadOnlyList<Guid> workflowIds)
    {
        foreach (var jobId in jobIds) InsertRunWait(connection, tx, runId, "job", jobId);
        foreach (var wfId in workflowIds) InsertRunWait(connection, tx, runId, "workflow", wfId);
    }

    private static void InsertRunWait(SqliteConnection connection, SqliteTransaction tx, Guid runId, string kind, Guid targetId)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO workflow_run_waits (run_id, target_kind, target_id) VALUES ($run, $kind, $target);";
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        cmd.Parameters.AddWithValue("$kind", kind);
        cmd.Parameters.AddWithValue("$target", targetId.ToString());
        cmd.ExecuteNonQuery();
    }

    /// <summary>Evaluates waiting jobs and waiting workflows to a fixed point. Returns true if any transitioned.</summary>
    public bool Evaluate(FactoryMembership member)
    {
        var any = false;
        for (var pass = 0; pass < 64; pass++)
        {
            var moved = EvaluateJobWaits() | EvaluateWorkflowWaits(member);
            if (!moved) break;
            any = true;
        }
        return any;
    }

    private bool EvaluateJobWaits()
    {
        var jobIds = new List<Guid>();
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT DISTINCT job_id FROM workflow_job_waits;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) jobIds.Add(Guid.Parse(reader.GetString(0)));
        }

        var moved = false;
        foreach (var jobId in jobIds)
        {
            var job = jobsStore.GetJob(jobId);
            if (job is null || job.Status.IsTerminal() || job.WorkflowDependenciesMet || job.Draft.DependsOnWorkflows is not { Count: > 0 } wfIds)
            {
                using var connection = database.Open();
                using var tx = connection.BeginTransaction();
                DeleteJobWaits(connection, tx, jobId);
                tx.Commit();
                continue;
            }

            string? failedReason = null;
            var results = new List<WorkflowDependencyResult>(wfIds.Count);
            var allSucceeded = true;
            foreach (var wfId in wfIds)
            {
                var outcome = OutcomeOf(wfId);
                if (outcome.Decision == WaitDecision.Failed)
                {
                    failedReason = outcome.Reason;
                    allSucceeded = false;
                    break;
                }
                if (outcome.Decision == WaitDecision.Undecided)
                {
                    allSucceeded = false;
                }
                else
                {
                    results.Add(outcome.Result!);
                }
            }

            if (failedReason is not null)
            {
                ledger.RecordBatch([new JobCancelled { JobId = jobId, Reason = failedReason }],
                    (conn, tx) => DeleteJobWaits(conn, tx, jobId));
                moved = true;
            }
            else if (allSucceeded)
            {
                ledger.RecordBatch([new JobWorkflowDependenciesMet { JobId = jobId, Workflows = results }],
                    (conn, tx) => DeleteJobWaits(conn, tx, jobId));
                moved = true;
            }
        }
        return moved;
    }

    private bool EvaluateWorkflowWaits(FactoryMembership member)
    {
        var runIds = new List<Guid>();
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT id FROM workflow_runs WHERE wait_state = 'Waiting' ORDER BY created_at;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) runIds.Add(Guid.Parse(reader.GetString(0)));
        }

        var moved = false;
        foreach (var runId in runIds)
        {
            if (store.Get(runId) is not { WaitState: "Waiting" } run) continue;
            string? failedReason = null;
            var allReady = true;
            var wfResults = new List<WorkflowDependencyResult>();

            foreach (var depJobId in run.DependsOn ?? [])
            {
                var depJob = jobsStore.GetJob(depJobId);
                if (depJob is null || depJob.Status == JobStatus.Cancelled)
                {
                    failedReason = $"dependency-failed: {depJobId}";
                    allReady = false;
                    break;
                }
                if (depJob.Status != JobStatus.Succeeded) allReady = false;
            }

            if (failedReason is null)
            {
                foreach (var wfId in run.DependsOnWorkflows ?? [])
                {
                    var outcome = OutcomeOf(wfId);
                    if (outcome.Decision == WaitDecision.Failed)
                    {
                        failedReason = outcome.Reason;
                        allReady = false;
                        break;
                    }
                    if (outcome.Decision == WaitDecision.Undecided) allReady = false;
                    else wfResults.Add(outcome.Result!);
                }
            }

            if (failedReason is not null)
            {
                CancelWaitingRun(member, run, failedReason);
                notifier.Publish(["workflows"]);
                moved = true;
            }
            else if (allReady)
            {
                ReleaseWaitingRun(member, run, wfResults);
                notifier.Publish(["workflows"]);
                moved = true;
            }
        }
        return moved;
    }

    internal void CancelWaitingRun(FactoryMembership member, WorkflowRun run, string? reason)
    {
        if (run.Schedule is { } loop) schedules.Stop(loop.Id);
        ledger.RecordBatch([], (connection, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            store.Save(connection, tx, run with
            {
                WaitState = "Cancelled",
                WaitReason = reason,
                Jobs = [.. run.Jobs.Select(j => j.Deferred ? j with { Status = "Cancelled" } : j)],
                Pauses = run.Pauses?.Select(p => p.Status is "Blocked" or "Paused" ? p with { Status = "Cancelled" } : p).ToArray(),
                SubRuns = run.SubRuns?.Select(s => s.Deferred ? s with { Status = "Cancelled" } : s).ToArray(),
            }, create: false);
            foreach (var batch in taskStore.ForRun(run.Id).Where(b => b.State is "Waiting" or "Review" or "Auditing"))
                WorkflowTaskStore.Transition(connection, tx, batch, "Cancelled", [.. batch.Tasks.Where(t => t.JobId is not null).Select(t => t with { Status = null })]);
        });
    }

    private void ReleaseWaitingRun(FactoryMembership member, WorkflowRun run, IReadOnlyList<WorkflowDependencyResult> wfResults)
    {
        var releasing = run with { WaitState = "Released" };
        var plan = releasing.Definition.Plan();
        var incoming = (run.DependsOn ?? [])
            .Concat(wfResults.SelectMany(w => w.TerminalJobIds))
            .Distinct()
            .Where(id => jobsStore.GetJob(id) is { Status: JobStatus.Succeeded } j && (!j.Draft.LocalOnly || run.Definition.LocalOnly))
            .Take(JobDraftParser.MaxDependencies)
            .ToArray();
        var (updated, events, createdRuns) = WorkflowProgress.Advance(
            releasing, plan, null, time.GetUtcNow(), store.TerminalJobs, jobsStore.GetJob,
            incoming: incoming.Length == 0 ? null : incoming);
        var emitted = events.Select(e => e.JobId).ToHashSet();
        ledger.RecordBatch(budgets.Hold(run.Id, events), (connection, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            store.Save(connection, tx, updated, create: false);
            WorkflowTaskStore.Register(connection, tx, updated, emitted);
            foreach (var child in createdRuns)
            {
                store.Save(connection, tx, child, create: true);
                WorkflowTaskStore.Register(connection, tx, child, emitted);
            }
        });
        if (new[] { updated }.Concat(createdRuns).Any(r => r.Pauses?.Any(p => p.Status == "Paused" && p.Email == "Pending") == true))
            notifications.Wake();
    }

    public WorkflowRun Annotate(WorkflowRun run) => run with
    {
        RunsAfter = RunsAfterForWorkflow(run),
        WaitingOnIt = WaitingOnWorkflow(run.Id),
    };

    public IReadOnlyList<ChainLink>? RunsAfterForJob(JobState job)
    {
        var links = BuildRunsAfter(job.Draft.DependsOnWorkflows, job.Draft.DependsOn);
        return links.Length == 0 ? null : links;
    }

    public ChainLink[]? RunsAfterForWorkflow(WorkflowRun run)
    {
        var links = BuildRunsAfter(run.DependsOnWorkflows, run.DependsOn);
        return links.Length == 0 ? null : links;
    }

    private ChainLink[] BuildRunsAfter(IReadOnlyList<Guid>? workflowIds, IReadOnlyList<Guid>? jobIds)
    {
        var list = new List<ChainLink>();
        foreach (var wfId in workflowIds ?? [])
        {
            if (store.Get(wfId) is { } wf)
                list.Add(new("workflow", wfId, wf.Definition.Title, wf.Status, Direct: true, Detail: WorkflowDetail(wf)));
            else
                list.Add(new("workflow", wfId, $"workflow {wfId.ToString()[..8]}", "Unknown", Direct: true));
        }
        foreach (var jobId in jobIds ?? [])
        {
            if (jobsStore.GetJob(jobId) is { } j)
                list.Add(new("job", jobId, j.Draft.Title, j.Status.ToString(), Direct: true));
            else
                list.Add(new("job", jobId, $"job {jobId.ToString()[..8]}", "Unknown", Direct: true));
        }
        return [.. list];
    }

    private string? WorkflowDetail(WorkflowRun wf)
    {
        if (!TreeHasPendingWork(wf) || wf.WaitState == "Waiting" || wf.Count == 0) return null;
        var ended = WorkflowStore.Members(wf, store.Get)
            .Select(m => jobsStore.GetJob(m.JobId))
            .Count(j => j is not null && j.Status.IsTerminal());
        return $"{ended} of {wf.Count} {(wf.Count == 1 ? "job" : "jobs")}";
    }

    public IReadOnlyList<ChainLink>? WaitingOnJob(Guid jobId)
    {
        var links = CollectWaiting("job", jobId);
        return links.Length == 0 ? null : links;
    }

    public ChainLink[]? WaitingOnWorkflow(Guid runId)
    {
        var links = CollectWaiting("workflow", runId);
        return links.Length == 0 ? null : links;
    }

    private ChainLink[] CollectWaiting(string rootKind, Guid rootId)
    {
        using var connection = database.Open();
        var visited = new HashSet<(string Kind, Guid Id)> { (rootKind, rootId) };
        var queue = new Queue<(string Kind, Guid Id, int Depth)>();
        queue.Enqueue((rootKind, rootId, 0));
        var results = new List<ChainLink>();

        while (queue.TryDequeue(out var current))
        {
            foreach (var (depKind, depId) in DirectDependents(connection, current.Kind, current.Id))
            {
                if (!visited.Add((depKind, depId))) continue;
                var nextDepth = current.Depth + 1;
                if (depKind == "workflow")
                {
                    if (store.Get(depId) is not { } wf) continue;
                    var status = wf.Status;
                    if (nextDepth == 1 || status == "Blocked")
                        results.Add(new("workflow", depId, wf.Definition.Title, status, Direct: nextDepth == 1));
                    if (status == "Blocked")
                        queue.Enqueue(("workflow", depId, nextDepth));
                }
                else
                {
                    if (jobsStore.GetJob(depId) is not { } j) continue;
                    var status = j.Status.ToString();
                    if (nextDepth == 1 || j.Status == JobStatus.Blocked)
                        results.Add(new("job", depId, j.Draft.Title, status, Direct: nextDepth == 1));
                    if (j.Status == JobStatus.Blocked)
                        queue.Enqueue(("job", depId, nextDepth));
                }
            }
        }
        return [.. results];
    }

    private List<(string Kind, Guid Id)> DirectDependents(SqliteConnection connection, string kind, Guid id)
    {
        var list = new List<(string Kind, Guid Id)>();
        var idStr = id.ToString();

        using (var wfCmd = connection.CreateCommand())
        {
            wfCmd.CommandText = "SELECT run_id FROM workflow_run_waits WHERE target_kind = $kind AND target_id = $id;";
            wfCmd.Parameters.AddWithValue("$kind", kind);
            wfCmd.Parameters.AddWithValue("$id", idStr);
            using var reader = wfCmd.ExecuteReader();
            while (reader.Read()) list.Add(("workflow", Guid.Parse(reader.GetString(0))));
        }

        if (kind == "job")
        {
            using var jobCmd = connection.CreateCommand();
            jobCmd.CommandText = "SELECT job_id FROM job_dependencies WHERE depends_on = $id;";
            jobCmd.Parameters.AddWithValue("$id", idStr);
            using var reader = jobCmd.ExecuteReader();
            while (reader.Read()) list.Add(("job", Guid.Parse(reader.GetString(0))));
        }
        else
        {
            var jobIds = new HashSet<Guid>();
            using (var waitCmd = connection.CreateCommand())
            {
                waitCmd.CommandText = "SELECT job_id FROM workflow_job_waits WHERE workflow_run_id = $id;";
                waitCmd.Parameters.AddWithValue("$id", idStr);
                using var reader = waitCmd.ExecuteReader();
                while (reader.Read()) jobIds.Add(Guid.Parse(reader.GetString(0)));
            }
            using (var scanCmd = connection.CreateCommand())
            {
                scanCmd.CommandText = "SELECT job_id FROM jobs WHERE instr(state, $id) > 0;";
                scanCmd.Parameters.AddWithValue("$id", idStr);
                using var reader = scanCmd.ExecuteReader();
                while (reader.Read())
                {
                    var candidate = Guid.Parse(reader.GetString(0));
                    if (jobIds.Contains(candidate)) continue;
                    if (jobsStore.GetJob(candidate)?.Draft.DependsOnWorkflows?.Contains(id) == true)
                        jobIds.Add(candidate);
                }
            }
            foreach (var jid in jobIds) list.Add(("job", jid));
        }

        return list;
    }

    public (string? Step, string? Cause) BlockedSummary(WorkflowRun run)
    {
        var items = new List<(string Kind, string Title, bool Pending)>();
        foreach (var wfId in run.DependsOnWorkflows ?? [])
        {
            var wf = store.Get(wfId);
            var title = wf?.Definition.Title ?? $"workflow {wfId.ToString()[..8]}";
            var pending = wf is null || OutcomeOf(wfId).Decision != WaitDecision.Succeeded;
            items.Add(("workflow", title, pending));
        }
        foreach (var jobId in run.DependsOn ?? [])
        {
            var j = jobsStore.GetJob(jobId);
            var title = j?.Draft.Title ?? $"job {jobId.ToString()[..8]}";
            var pending = j?.Status != JobStatus.Succeeded;
            items.Add(("job", title, pending));
        }
        var active = items.Where(i => i.Pending).ToList();
        if (active.Count == 0) active = items;
        if (active.Count == 0) return (null, null);

        var first = active[0].Title;
        var rest = active.Skip(1).ToList();
        if (rest.Count == 0) return (first, null);

        var extraWfs = rest.Count(r => r.Kind == "workflow");
        var extraJobs = rest.Count(r => r.Kind == "job");
        var cause = (extraWfs, extraJobs) switch
        {
            (0, 1) => "1 job",
            (0, var j) => $"{j} jobs",
            (1, 0) => "1 workflow",
            (var w, 0) => $"{w} workflows",
            _ => $"{rest.Count} more",
        };
        return (first, cause);
    }

    /// <summary>Whether <paramref name="targetJobId"/> is reachable upstream from the given job and workflow prerequisites.</summary>
    public bool ReachesJob(IEnumerable<Guid> fromJobs, IEnumerable<Guid>? fromWorkflows, Guid targetJobId)
    {
        var seenJobs = new HashSet<Guid>();
        var seenWorkflows = new HashSet<Guid>();
        var jobWork = new Stack<Guid>(fromJobs);
        var wfWork = new Stack<Guid>(fromWorkflows ?? []);

        while (jobWork.Count > 0 || wfWork.Count > 0)
        {
            while (jobWork.TryPop(out var jid))
            {
                if (jid == targetJobId) return true;
                if (!seenJobs.Add(jid) || jobsStore.GetJob(jid) is not { } job) continue;
                foreach (var nextJob in job.Draft.DependsOn) jobWork.Push(nextJob);
                foreach (var nextWf in job.Draft.DependsOnWorkflows ?? []) wfWork.Push(nextWf);
            }
            while (wfWork.TryPop(out var wid))
            {
                if (!seenWorkflows.Add(wid) || store.Get(wid) is not { } wf) continue;
                foreach (var (memberJob, _, _) in WorkflowStore.Members(wf, store.Get))
                    jobWork.Push(memberJob);
                foreach (var depJob in wf.DependsOn ?? []) jobWork.Push(depJob);
                foreach (var depWf in wf.DependsOnWorkflows ?? []) wfWork.Push(depWf);
            }
        }
        return false;
    }

    /// <summary>Whether <paramref name="targetRunId"/> is reachable upstream from the given job and workflow prerequisites.</summary>
    public bool ReachesWorkflow(IEnumerable<Guid>? fromJobs, IEnumerable<Guid>? fromWorkflows, Guid targetRunId)
    {
        var seenJobs = new HashSet<Guid>();
        var seenWorkflows = new HashSet<Guid>();
        var jobWork = new Stack<Guid>(fromJobs ?? []);
        var wfWork = new Stack<Guid>(fromWorkflows ?? []);

        while (jobWork.Count > 0 || wfWork.Count > 0)
        {
            while (wfWork.TryPop(out var wid))
            {
                if (wid == targetRunId) return true;
                if (!seenWorkflows.Add(wid) || store.Get(wid) is not { } wf) continue;
                foreach (var (memberJob, _, _) in WorkflowStore.Members(wf, store.Get))
                    jobWork.Push(memberJob);
                foreach (var depJob in wf.DependsOn ?? []) jobWork.Push(depJob);
                foreach (var depWf in wf.DependsOnWorkflows ?? []) wfWork.Push(depWf);
            }
            while (jobWork.TryPop(out var jid))
            {
                if (!seenJobs.Add(jid) || jobsStore.GetJob(jid) is not { } job) continue;
                foreach (var nextJob in job.Draft.DependsOn) jobWork.Push(nextJob);
                foreach (var nextWf in job.Draft.DependsOnWorkflows ?? []) wfWork.Push(nextWf);
            }
        }
        return false;
    }
}

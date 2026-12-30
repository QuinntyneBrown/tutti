using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

internal sealed record RestartRequest(Guid RequestId, string? Message = null, bool Tutti = false);
internal sealed record RestartView(Guid RequestId, string State, string? Baseline, Guid? JobId, Guid? Replacement);
internal sealed record RestartState(Guid RunId, RestartView View, string? Message)
{
    internal bool Pending => View.State is "Stopping" or "Repairing" or "Waiting";
}
internal sealed record ReportJob(Guid Id, string Title, string Status, bool CanCancel, bool CanRestart);
internal sealed record ReportControls(ReportJob[] Jobs, RestartView? Restart);

// L2-336. Keep owner text only until it becomes a local job. Neither the report nor the control API returns it.
public sealed class WorkflowRestarts(NodeDatabase database, WorkflowStore runs, LedgerStore jobs, Redactor redactor)
{
    internal ReportControls Controls(Guid id)
    {
        var state = Latest(id);
        if (runs.Get(id) is not { } run || state is { Pending: true } or { View.State: "Restarted" })
            return new([], state?.View);
        HashSet<Guid>? eligible = null;
        var rows = new List<ReportJob>();
        foreach (var member in WorkflowStore.Members(run, runs.Get).DistinctBy(m => m.JobId))
        {
            if (jobs.GetJob(member.JobId) is not { } job) continue;
            var cancel = job.Status.IsActive();
            if (job.Status is JobStatus.Failed or JobStatus.Cancelled)
                eligible ??= new WorkflowRecovery(runs, jobs).Plan(run).Steps.Select(s => s.JobId).ToHashSet();
            var restart = eligible?.Contains(job.JobId) == true;
            if (!cancel && !restart) continue;
            rows.Add(new(job.JobId, redactor.MaskPaths(redactor.Redact(job.Draft.Title)),
                cancel && job.CancelRequested ? "Cancelling" : job.Status.ToString(), cancel && !job.CancelRequested, restart));
        }
        return new([.. rows], state?.View);
    }

    internal RestartState? Latest(Guid id) => Read("run_id=$id ORDER BY rowid DESC LIMIT 1", id).SingleOrDefault();
    internal RestartState? Find(Guid key) => Read("request_id=$id", key).SingleOrDefault();
    internal List<RestartState> Pending() => Read("state IN ('Stopping','Repairing','Waiting')", null);

    private List<RestartState> Read(string filter, Guid? id)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT run_id,request_id,state,baseline,job_id,replacement,message FROM workflow_restarts WHERE " + filter;
        if (id != null) cmd.Parameters.AddWithValue("$id", id.ToString());
        var rows = new List<RestartState>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            rows.Add(new(reader.GetGuid(0), new(reader.GetGuid(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetGuid(4),
                reader.IsDBNull(5) ? null : reader.GetGuid(5)), reader.IsDBNull(6) ? null : reader.GetString(6)));
        return rows;
    }

    internal static void Save(SqliteConnection db, SqliteTransaction tx, RestartState row)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO workflow_restarts(request_id,run_id,state,message,baseline,job_id,replacement)
            VALUES($request,$run,$state,$message,$baseline,$job,$next)
            ON CONFLICT(request_id) DO UPDATE SET state=excluded.state, message=excluded.message,
                baseline=excluded.baseline, job_id=excluded.job_id, replacement=excluded.replacement
            """;
        cmd.Parameters.AddWithValue("$request", row.View.RequestId.ToString());
        cmd.Parameters.AddWithValue("$run", row.RunId.ToString());
        cmd.Parameters.AddWithValue("$state", row.View.State);
        cmd.Parameters.AddWithValue("$message", (object?)row.Message ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$baseline", (object?)row.View.Baseline ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$job", (object?)row.View.JobId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$next", (object?)row.View.Replacement?.ToString() ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}

public sealed partial class WorkflowService
{
    internal RestartState? Restart(Guid id, RestartRequest request)
    {
        var message = request.Message?.Trim() ?? "";
        if (request.RequestId == Guid.Empty || message.Length > 8000 || message.Contains('\0') || request.Tutti && message.Length == 0)
            throw new WorkflowException("Use a request ID and up to 8,000 characters. A Tutti repair needs a message.");
        var tutti = request.Tutti || Regex.IsMatch(message, @"\btutti\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        lock (_gate)
        {
            if (factory.Membership is not { } member || store.Get(id) is not { ParentRunId: null } run) return null;
            if (restarts.Find(request.RequestId) is { } prior)
                return prior.RunId == id ? prior : throw new WorkflowException("Request ID already used.", conflict: true);
            if (restarts.Latest(id) is { Pending: true } or { View.State: "Restarted" })
                throw new WorkflowException("A restart already exists. Check the current report.", conflict: true);
            var row = new RestartState(id, new(request.RequestId, "Stopping", tutti ? HealthReport.Version : null, null, null), message);
            CommitRestart(member, row);
            Wake();
            return AdvanceRestart(member, run, row);
        }
    }

    internal bool CancelRestart(Guid id, Guid key)
    {
        lock (_gate)
        {
            if (factory.Membership is not { } member || restarts.Find(key) is not { } row || row.RunId != id) return false;
            if (!row.Pending) return row.View.State == "Cancelled";
            LedgerEvent[] cancel = row.View.JobId is Guid job && jobsStore.GetJob(job)?.Status.IsActive() == true
                ? [new JobCancelRequested { JobId = job }] : [];
            CommitRestart(member, row with { View = row.View with { State = "Cancelled" }, Message = null }, cancel);
            return true;
        }
    }

    private RestartState CommitRestart(FactoryMembership member, RestartState row, LedgerEvent[]? events = null)
    {
        ledger.RecordBatch(events ?? [], (db, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            WorkflowRestarts.Save(db, tx, row);
        });
        return row;
    }

    private void ProcessRestarts(FactoryMembership member)
    {
        foreach (var row in restarts.Pending())
        {
            try
            {
                if (store.Get(row.RunId) is { } run) AdvanceRestart(member, run, row);
            }
            catch (WorkflowException ex)
            {
                logger.LogWarning(ex, "Cannot restart workflow {Run}", row.RunId);
                CommitRestart(member, row with { View = row.View with { State = "Failed" }, Message = null });
            }
            catch (Exception ex) { logger.LogWarning(ex, "Will retry restart of workflow {Run}", row.RunId); }
        }
    }

    private RestartState AdvanceRestart(FactoryMembership member, WorkflowRun run, RestartState row)
    {
        var view = row.View;
        if (view.State == "Stopping")
        {
            var live = budgets.Tree(run).SelectMany(r => r.JobIds).Select(jobsStore.GetJob)
                .OfType<JobState>().Where(j => j.Status.IsActive()).ToArray();
            if (live.Any(j => !j.CancelRequested) || run.Schedule is { Stopped: false } || run.HasPendingWork && live.Length == 0)
                StopRun(run.Id);
            if (live.Any(j => jobsStore.GetJob(j.JobId)?.Status.IsActive() == true)) return row;
            if (!string.IsNullOrEmpty(row.Message))
            {
                var jobId = Guid.NewGuid();
                var tutti = view.Baseline != null;
                var draft = new JobDraft
                {
                    Title = tutti ? "Fix Tutti before workflow restart" : "Prepare workflow restart",
                    Prompt = tutti ? $"""
                        {row.Message}

                        Follow AGENTS.md and the creating-and-implementing-issues skill in this Tutti checkout.
                        Enable the repository hooks with git config core.hooksPath .githooks before committing.
                        Test and publish the fixes to main and verify the push. Tutti will wait for the update.
                        """ : row.Message,
                    LocalOnly = true, MaxAttempts = 1, DedupKey = $"restart:{jobId:N}",
                    Repository = tutti ? new("https://github.com/QuinntyneBrown/tutti", "main") : null,
                    RequiredCapabilities = tutti ? [Scheduling.Eligibility.Git, Scheduling.Eligibility.Publish] : []
                };
                return CommitRestart(member, new(run.Id, view with { State = "Repairing", JobId = jobId,
                    Baseline = tutti ? HealthReport.Version : null }, null), [new JobCreated { JobId = jobId, Draft = draft }]);
            }
        }
        if (view.JobId is Guid job)
        {
            var prerequisite = jobsStore.GetJob(job);
            if (prerequisite is { CancelRequested: true } or { Status: JobStatus.Cancelled })
                return CommitRestart(member, new(run.Id, view with { State = "Cancelled" }, null));
            if (prerequisite?.Status.IsActive() == true) return row;
            if (prerequisite?.Status != JobStatus.Succeeded)
                return CommitRestart(member, new(run.Id, view with { State = "Failed" }, null));
            if (view.Baseline != null && (!Version.TryParse(view.Baseline, out var before) ||
                !Version.TryParse(HealthReport.Version, out var current) || current <= before))
                return view.State == "Waiting" ? row : CommitRestart(member, new(run.Id, view with { State = "Waiting" }, null));
        }

        // The local-only prerequisite must not be referenced by replicated job drafts.
        // Publish the original graph only now, atomically recording the replacement ID.
        var replacement = Guid.NewGuid();
        var released = new RestartState(run.Id, view with { State = "Restarted", Replacement = replacement }, null);
        var origin = new WorkflowOrigin(() => null, (db, tx, _) => WorkflowRestarts.Save(db, tx, released));
        StartCore(new(replacement, run.Definition, TemplateId: run.TemplateId,
            DependsOn: run.DependsOn, DependsOnWorkflows: run.DependsOnWorkflows), origin, run);
        return released;
    }
}

using System.Security.Cryptography;
using System.Text.Json;
using Tutti.Node.Api;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Observability;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

internal sealed record ReportMachine(Guid Id, string Name, string? Version, string Status, int Completed, int Remaining);
internal sealed record ReportFailure(Guid JobId, string Title, string Machine, string Cause, int? Issue);
internal sealed record ReportCard(Guid RunId, Guid ArtifactId, string Title, DateTimeOffset Updated, bool Active,
    string Status, string Grade, string Summary, int Completed, int Remaining, int Unassigned, int Cancelled,
    ReportMachine[] Machines, ReportFailure[] Failures)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReportControls? Controls { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int PendingIssues { get; init; }
}

// L2-335. Only the coordinator stores workflow_runs. Registration is atomic with creation of the root.
public sealed class WorkflowReports(NodeDatabase database, WorkflowStore runs, LedgerStore ledger, LocalLedger local,
    ArtifactLibrary library, FactoryDiagnostics diagnostics, IssueStore issues, Redactor redactor,
    WorkflowRestarts restarts, TimeProvider clock, ILogger<WorkflowReports> logger)
{
    private readonly Lock gate = new();
    private HashSet<Guid>? unregistered;
    private readonly HashSet<Guid> unreadable = [];
    private long lastVersion = -1;
    private DateTimeOffset nextCheck;

    internal void Start(Guid id)
    {
        lock (gate) Refresh(id, clock.GetUtcNow(), true, starting: true);
    }

    internal void Tick()
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            var version = ledger.Version;
            var check = lastVersion != version || now >= nextCheck;
            lastVersion = version;
            if (check) nextCheck = now.AddSeconds(30);
            using var db = database.Open();
            using var cmd = db.CreateCommand();
            if (unregistered is null)
            {
                // New roots register atomically. Only pre-migration roots may lack a report.
                cmd.CommandText = """
                    SELECT id FROM workflow_runs r WHERE parent_run_id IS NULL
                    AND NOT EXISTS (SELECT 1 FROM workflow_reports WHERE run_id=r.id)
                    """;
                using var reader = cmd.ExecuteReader();
                var ids = new HashSet<Guid>();
                while (reader.Read()) ids.Add(reader.GetGuid(0));
                unregistered = ids;
            }
            if (check)
                foreach (var id in unregistered.ToArray())
                {
                    if (!TryRead(id, () => runs.Get(id), out var run)) continue;
                    if (run is { HasPendingWork: true, Status: not ("Failed" or "Cancelled") })
                    {
                        cmd.CommandText = "INSERT OR IGNORE INTO workflow_reports(run_id,due) VALUES($id,0)";
                        cmd.Parameters.AddWithValue("$id", id.ToString());
                        cmd.ExecuteNonQuery();
                        cmd.Parameters.Clear();
                    }
                    unregistered.Remove(id);
                }
            cmd.CommandText = "SELECT run_id,due FROM workflow_reports WHERE due <= $now OR ($check AND active=1)";
            cmd.Parameters.AddWithValue("$now", now.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$check", check);
            var pending = new List<(Guid Id, bool Due)>();
            using (var reader = cmd.ExecuteReader())
                while (reader.Read()) pending.Add((reader.GetGuid(0), reader.GetInt64(1) <= now.ToUnixTimeMilliseconds()));
            foreach (var row in pending) Refresh(row.Id, now, row.Due);
        }
    }

    internal List<ReportCard> List(bool controls = false)
    {
        Tick();
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT snapshot FROM workflow_reports WHERE snapshot IS NOT NULL AND (
                active=1 OR run_id IN (SELECT run_id FROM workflow_restarts WHERE state IN ('Stopping','Repairing','Waiting'))
                OR run_id IN (SELECT run_id FROM workflow_reports WHERE active=0 ORDER BY updated DESC LIMIT 10))
            ORDER BY active DESC, updated DESC
            """;
        var cards = new List<ReportCard>();
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) cards.Add(JsonSerializer.Deserialize<ReportCard>(reader.GetString(0), JsonSerializerOptions.Web)!);
        if (controls)
            for (var i = 0; i < cards.Count; i++)
            {
                var id = cards[i].RunId;
                if (TryRead(id, () => restarts.Controls(id), out var available))
                    cards[i] = cards[i] with { Controls = available };
            }
        return cards;
    }

    // Keep the last snapshot until this tree is readable. Never log serialized data or exception text.
    private bool TryRead<T>(Guid id, Func<T?> read, out T? value) where T : class
    {
        try
        {
            value = read();
            lock (gate) unreadable.Remove(id);
            return true;
        }
        catch (Exception ex)
        {
            value = null;
            ReadFailed(id, ex);
            return false;
        }
    }

    internal void ReadFailed(Guid id, Exception ex)
    {
        lock (gate)
            if (unreadable.Add(id))
                logger.LogWarning("Cannot read workflow {RunId} at {Field}. Will retry.",
                    id, ex is WorkflowTaskStore.InvalidTasksException ? "workflow_generators.tasks" : "workflow_runs");
    }

    private void Refresh(Guid id, DateTimeOffset now, bool due, bool starting = false)
    {
        try
        {
            if (!TryRead(id, () => runs.Get(id), out var run) || run is null || (!due && run.HasPendingWork)) return;
            using var db = database.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT snapshot FROM workflow_reports WHERE run_id=$id";
            cmd.Parameters.AddWithValue("$id", id.ToString());
            var previous = cmd.ExecuteScalar() is string json
                ? JsonSerializer.Deserialize<ReportCard>(json, JsonSerializerOptions.Web) : null;
            // A ledger wakeup may have already published the initial snapshot.
            if (starting && previous != null) return;
            if (previous?.Updated >= now) now = previous.Updated.AddTicks(1);
            Publish(Build(run, previous, now), run.CreatedAt);
        }
        catch (Exception ex)
        {
            // Reporting must never reject or replay an already committed workflow.
            logger.LogWarning(ex, "Could not publish report for workflow {RunId}", id);
        }
    }

    private string Label(string value)
    {
        var safe = redactor.MaskPaths(redactor.Redact(value)).ReplaceLineEndings(" ");
        return safe[..Math.Min(safe.Length, 120)];
    }

    private ReportCard Build(WorkflowRun run, ReportCard? previous, DateTimeOffset now)
    {
        var machines = (previous?.Machines ?? []).ToDictionary(m => m.Id,
            m => m with { Status = "offline", Completed = 0, Remaining = 0 });
        foreach (var worker in diagnostics.Computers())
            machines[worker.Id] = new(worker.Id, Label(worker.Name),
                worker.Version is string version ? Label(version) : machines.GetValueOrDefault(worker.Id)?.Version,
                worker.Unreachable ? "unreachable" : worker.Status, 0, 0);

        int completed = 0, remaining = 0, unassigned = 0, cancelled = 0;
        var failures = new List<ReportFailure>();
        // A nested definition can be waiting for a predecessor before it has a run or job IDs.
        var tree = new List<WorkflowRun> { run };
        WorkflowRun? Child(Guid id)
        {
            var child = runs.Get(id);
            if (child != null) tree.Add(child);
            return child;
        }
        var members = WorkflowStore.Members(run, Child).Select(m => m.JobId).ToHashSet();
        foreach (var scope in tree)
        {
            foreach (var sub in scope.SubRuns ?? [])
            {
                if (!sub.Deferred || !WorkflowStore.Pending(sub.Status) || !run.HasPendingWork) continue;
                var definition = scope.Definition.Cards.First(c => c.Id == sub.CardId).Workflow!;
                var count = PlannedJobs(definition);
                unassigned += count;
                remaining += count;
            }
        }
        var replaced = tree.SelectMany(r => r.Resumes ?? []).SelectMany(r => r.Steps).Select(s => s.Was);
        foreach (var id in members.Union(replaced))
        {
            var job = ledger.GetJob(id);
            if (!members.Contains(id) && job?.Status != JobStatus.Failed) continue;
            var done = job?.Status == JobStatus.Succeeded;
            var left = job == null ? run.HasPendingWork : job.Status.IsActive();
            if (done) completed++;
            if (left) remaining++;
            if (job?.Status == JobStatus.Cancelled || (job == null && !left)) cancelled++;
            if (job?.Node is not Guid worker)
            {
                if (left) unassigned++;
                if (job?.Status == JobStatus.Failed) Failure(job, "Unknown", null);
                continue;
            }
            var machine = machines.GetValueOrDefault(worker) ?? new(worker, worker.ToString("N")[..8], null, "unknown", 0, 0);
            machines[worker] = machine with
            {
                Completed = machine.Completed + (done ? 1 : 0),
                Remaining = machine.Remaining + (left ? 1 : 0)
            };
            if (job.Status != JobStatus.Failed) continue;
            int? number = worker == local.NodeId ? issues.LocalFailureNumber(job) :
                job.Draft.LocalOnly ? null : Reference(run.Id, job.JobId, worker);
            Failure(job, machine.Name, number);
        }

        var (grade, summary) = run.Status switch
        {
            "Failed" => ("F", "A step failed. Review its issue and fix the cause before resuming."),
            "Cancelled" => ("D", "The run stopped. Check unfinished steps before restarting."),
            "Paused" or "Blocked" or "Needs review" => ("C", "Work is waiting. Open the run to review dependencies or provide the requested decision."),
            "Completed with gaps" => ("B", "Some steps were skipped. Review the gaps before using the results."),
            "Succeeded" => ("A", "Work finished successfully. Review the results."),
            _ when failures.Count > 0 => ("D", "A step failed while work continues. Check the repair and the worker issue."),
            _ when machines.Values.Select(m => m.Version).OfType<string>().Distinct().Skip(1).Any() =>
                ("B", "Computers are running different Tutti versions. Check for updates before assigning more work."),
            _ when machines.Values.Any(m => m.Status != "online") => ("B", "Some computers are unavailable. Check their connections and remaining assignments."),
            _ => ("A", "Work is proceeding. Continue monitoring.")
        };
        var pendingIssues = issues.PendingForRun(run.Id);
        if (pendingIssues > 0) summary += $" ({pendingIssues} pending issue report{(pendingIssues == 1 ? "" : "s")} awaiting retry.)";
        return new(run.Id, previous?.ArtifactId ?? Guid.NewGuid(), Label(run.Definition.Title), now, run.HasPendingWork,
            run.Status, grade, summary, completed, remaining, unassigned, cancelled, [.. machines.Values], [.. failures])
        {
            PendingIssues = pendingIssues,
        };

        void Failure(JobState job, string name, int? number) => failures.Add(new(job.JobId, Label(job.Draft.Title), name,
            (FailureCauses.Of(job) ?? "failed").Replace('-', ' '), number));
    }

    private static int PlannedJobs(WorkflowDefinition definition) =>
        definition.Cards.Sum(c => c.Workflow != null ? PlannedJobs(c.Workflow) : c.Kind == "pause" ? 0 : 1);

    private int? Reference(Guid run, Guid job, Guid worker)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO workflow_issue_refs(job,worker,run_id) VALUES($job,$worker,$run);
            SELECT number FROM workflow_issue_refs WHERE job=$job AND worker=$worker;
            """;
        cmd.Parameters.AddWithValue("$job", job.ToString());
        cmd.Parameters.AddWithValue("$worker", worker.ToString());
        cmd.Parameters.AddWithValue("$run", run.ToString());
        return cmd.ExecuteScalar() is long number ? (int)number : null;
    }

    private void Publish(ReportCard card, DateTimeOffset created)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(card, JsonSerializerOptions.Web);
        if (bytes.Length > library.Limit) throw new IOException("Report exceeds the artifact limit");
        var version = Guid.NewGuid();
        var file = new LibraryFile(card.ArtifactId, version, local.NodeId, $"report-{card.RunId:N}.json",
            "Workflow report card", "application/json", bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)),
            created, card.Updated, WorkflowId: card.RunId, LocalOnly: true);
        var path = library.Location(version);
        var stage = library.Stage(version);
        try
        {
            File.WriteAllBytes(stage, bytes);
            File.Move(stage, path);
            using var db = database.Open();
            using var tx = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                UPDATE workflow_reports SET snapshot=$snapshot, updated=$now, active=$active, due=$due WHERE run_id=$run
                """;
            cmd.Parameters.AddWithValue("$snapshot", System.Text.Encoding.UTF8.GetString(bytes));
            cmd.Parameters.AddWithValue("$now", card.Updated.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$active", card.Active);
            cmd.Parameters.AddWithValue("$due", card.Active ? card.Updated.AddMinutes(5).ToUnixTimeMilliseconds() : DBNull.Value);
            cmd.Parameters.AddWithValue("$run", card.RunId.ToString());
            if (cmd.ExecuteNonQuery() != 1) throw new IOException("Workflow removed");
            ArtifactLibrary.Write(db, tx, file);
            tx.Commit();
        }
        catch { File.Delete(path); throw; }
        finally { File.Delete(stage); }
    }
}

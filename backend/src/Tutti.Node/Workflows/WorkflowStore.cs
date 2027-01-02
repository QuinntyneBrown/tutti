using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowJob(int CardId, Guid JobId, string Status = "Queued",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Deferred = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Repair = false)
{
    /// <summary>Used up its attempts and is still tried (L2-359). Read from the ledger, never stored.</summary>
    internal bool Spent { get; init; }
}
/// <param name="Decisions">What the owner decided at a pause that asks for it, one for each round (L2-286).</param>
public sealed record WorkflowPause(int CardId, string Status, string Email,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PauseDecision[]? Decisions = null);
/// <summary>What a nested run got from the steps before it: their jobs, what is missing and the owner's answers.</summary>
internal sealed record WorkflowInherited(Guid[] After, string[] Gaps, string[] Given, Guid[]? Files = null);
public sealed record WorkflowSubRun(int CardId, Guid RunId, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Deferred = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Count = 0)
{
    /// <summary>Only steps that used up their attempts hold the nested run up (L2-359).</summary>
    internal bool Spent { get; init; }
}
public sealed record WorkflowSummary(Guid Id, string Title, DateTimeOffset CreatedAt, int Count, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPauses = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPendingWork = false)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool LocalOnly { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExternalOnly { get; init; }
    /// <summary>How many of its jobs ended, those of task lists and nested runs included (L2-294).</summary>
    public int Ended { get; init; }
    public string Lifecycle => HasPendingWork || WorkflowStore.Pending(Status) ? "Working" : "Done";
    public int Cancelling { get; init; }
    /// <summary>When the last job ended; null while the run goes on, and when none did.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? EndedAt { get; init; }
    /// <summary>The step that waits for the owner or failed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Step { get; init; }
    /// <summary>Why that step failed, from <see cref="Ledger.FailureCauses"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cause { get; init; }
    /// <summary>Whether the owner put this failure aside (L2-295).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Dismissed { get; init; }
    /// <summary>The saved workflow that the run was started from.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? TemplateId { get; init; }
}
public sealed record WorkflowRun(Guid Id, WorkflowDefinition Definition, DateTimeOffset CreatedAt, WorkflowJob[] Jobs,
    WorkflowSchedule? Schedule = null, WorkflowTaskBatch[]? TaskLists = null, WorkflowDefinition? Source = null,
    WorkflowPause[]? Pauses = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowSubRun[]? SubRuns = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ParentRunId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ParentCardId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowResume[]? Resumes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowRunClient? Client = null)
{
    [JsonIgnore]
    internal WorkflowInherited? Inherited { get; init; }

    /// <summary>The saved workflow that the run was started from (L2-294); null when there was none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? TemplateId { get; init; }

    /// <summary>Prerequisite job IDs this workflow run waits on before starting (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid[]? DependsOn { get; init; }

    /// <summary>Prerequisite top-level workflow run IDs this workflow run waits on before starting (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid[]? DependsOnWorkflows { get; init; }

    /// <summary>Chaining lifecycle state (<c>Waiting</c>, <c>Released</c> or <c>Cancelled</c>); null for unchained runs (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WaitState { get; init; }

    /// <summary>Why a chained run was cancelled before starting, e.g. <c>dependency-failed: …</c> (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WaitReason { get; init; }

    /// <summary>Resolved prerequisites (<c>Runs after</c>), populated on <c>GET /api/workflows/{id}</c> (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChainLink[]? RunsAfter { get; init; }

    /// <summary>Resolved waiting jobs and workflows (<c>Waiting on it</c>), populated on <c>GET /api/workflows/{id}</c> (L2-325).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChainLink[]? WaitingOnIt { get; init; }

    private IEnumerable<WorkflowTaskItem> Children =>
        (TaskLists ?? []).SelectMany(b => b.Jobs).Where(t => t.JobId is not null);
    // A failed branch can mask another branch that is still running in the summary.
    private IEnumerable<string> States => Jobs.Select(j => j.Status)
        .Concat((TaskLists ?? []).SelectMany(b => b.Outcomes()))
        .Concat((Pauses ?? []).Select(p => p.Status))
        .Concat((SubRuns ?? []).Select(s => s.Status));
    private static bool ActiveState(string state) =>
        state is WorkflowStore.Repairing or "Queued" or "Running" or "Paused" or "Waiting" or "Review" or "Needs review";

    private static bool PassableState(string state) =>
        state is "Succeeded" or "Continued" or WorkflowStore.Skipped or WorkflowStore.WithGaps;

    private bool HasReleasableBlocked()
    {
        var statuses = new Dictionary<int, string>();
        foreach (var j in Jobs) statuses[j.CardId] = j.Status;
        foreach (var p in Pauses ?? []) statuses[p.CardId] = p.Status;
        foreach (var s in SubRuns ?? []) statuses[s.CardId] = s.Status;
        foreach (var card in Definition.Cards)
        {
            if (statuses.GetValueOrDefault(card.Id) != "Blocked") continue;
            if (card.After.Length == 0 || card.After.All(id => statuses.TryGetValue(id, out var st) && PassableState(st)))
                return true;
        }
        return false;
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasPendingWork => WaitState == "Waiting" || (WaitState != "Cancelled" &&
        (States.Any(ActiveState) || (!States.Contains("Failed") && States.Contains("Blocked")) || HasReleasableBlocked()));

    /// <summary>Whether nothing but steps that used up their attempts can move this run on (L2-359).</summary>
    [JsonIgnore]
    internal bool Stuck => WaitState is null && (Jobs.Any(j => j.Spent) || (SubRuns ?? []).Any(s => s.Spent)) &&
        !Jobs.Where(j => !j.Spent).Select(j => j.Status)
            .Concat((TaskLists ?? []).SelectMany(b => b.Outcomes()))
            .Concat((Pauses ?? []).Select(p => p.Status))
            .Concat((SubRuns ?? []).Where(s => !s.Spent).Select(s => s.Status))
            .Any(ActiveState) && !HasReleasableBlocked();

    /// <summary>Whether this run decides itself what follows a step, which the ledger alone can't (L2-276, L2-325).</summary>
    [JsonIgnore]
    internal bool Watched => WaitState == "Waiting" || (HasPendingWork && (Definition.Cards.Any(c => c.Continues || c.Repairs) || Jobs.Any(j => j.Deferred && j.Status == "Blocked") || (SubRuns?.Any(s => s.Deferred && s.Status == "Blocked") ?? false)));

    /// <summary>Whether something is said to the owner about this run while it goes on (L2-281). Nested runs are part of the outer one.</summary>
    [JsonIgnore]
    internal bool Reported => ParentRunId is null && Definition.Unattended is { Email.Any: true } or { Limits: not null };

    /// <summary>The jobs that are in the ledger: its steps' and those of its task lists.</summary>
    [JsonIgnore]
    public IEnumerable<Guid> JobIds => Jobs.Where(j => !j.Deferred).Select(j => j.JobId).Concat(Children.Select(t => t.JobId!.Value));

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StepEvaluation[]? Evaluation { get; init; }
    public string Lifecycle => HasPendingWork || WorkflowStore.Pending(Status) ? "Working" : "Done";
    public int Count => Jobs.Length + Children.Count() + (SubRuns ?? []).Sum(s => s.Count);
    public string Status => WaitState == "Waiting" ? "Blocked" : WaitState == "Cancelled" ? "Cancelled" : WorkflowStore.StatusOf(States);
}

/// <summary>Local run definitions with job statuses read from the current ledger projection (L2-090).</summary>
public sealed class WorkflowStore(NodeDatabase database, WorkflowSchedules schedules, WorkflowTaskStore tasks)
{
    /// <summary>A step that failed and that the run went on without, and a run that has one (L2-276).</summary>
    internal const string Skipped = "Skipped", WithGaps = "Completed with gaps";
    /// <summary>A step that failed and gets a repair job as soon as the run is looked at.</summary>
    internal const string Repairing = "Repairing";

    internal static bool Pending(string state) =>
        state is Repairing or "Queued" or "Blocked" or "Running" or "Paused" or "Waiting" or "Review" or "Needs review";

    public static string StatusOf(IEnumerable<string> statuses)
    {
        var states = statuses.ToHashSet();
        if (states.Contains("Failed")) return "Failed";
        if (states.Contains("Paused")) return "Paused";
        if (states.Overlaps(["Review", "Needs review"])) return "Needs review";
        if (states.Contains("Running")) return "Running";
        if (states.Overlaps(["Queued", "Blocked", "Waiting", Repairing])) return "Queued";
        if (states.Contains("Cancelled")) return "Cancelled";
        return states.Overlaps([Skipped, WithGaps]) ? WithGaps : "Succeeded";
    }

    public void Save(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run, bool create)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = create ? """
            INSERT INTO workflow_runs (id, title, created_at, definition, jobs, loop_id, source, parent_run_id, parent_card_id, scored, watched, reported, inherited, template_id, wait_state, wait_reason, depends_on, depends_on_workflows)
            VALUES ($id, $title, $created, $definition, $jobs, $loop, $source, $parentRun, $parentCard, 1, $watched, $reported, $inherited, $template, $waitState, $waitReason, $dependsOn, $dependsOnWorkflows);
            """ : "UPDATE workflow_runs SET jobs = $jobs, watched = $watched, reported = $reported, wait_state = $waitState, wait_reason = $waitReason WHERE id = $id;";
        cmd.Parameters.AddWithValue("$watched", run.Watched ? 1 : 0);
        cmd.Parameters.AddWithValue("$reported", run.Reported ? 1 : 0);
        cmd.Parameters.AddWithValue("$waitState", (object?)run.WaitState ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$waitReason", (object?)run.WaitReason ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", run.Id.ToString());
        if (create)
        {
            cmd.Parameters.AddWithValue("$title", run.Definition.Title);
            cmd.Parameters.AddWithValue("$created", run.CreatedAt.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$definition", JsonSerializer.Serialize(run.Definition, WorkflowDefinition.Json));
            cmd.Parameters.AddWithValue("$source", run.Source is null ? DBNull.Value :
                JsonSerializer.Serialize(run.Source, WorkflowDefinition.Json));
            cmd.Parameters.AddWithValue("$loop", (object?)run.Schedule?.Id.ToString() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$parentRun", (object?)run.ParentRunId?.ToString() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$parentCard", (object?)run.ParentCardId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$template", (object?)run.TemplateId?.ToString() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$inherited", run.Inherited is null ? DBNull.Value : JsonSerializer.Serialize(run.Inherited, WorkflowDefinition.Json));
            cmd.Parameters.AddWithValue("$dependsOn", run.DependsOn is { Length: > 0 } ? JsonSerializer.Serialize(run.DependsOn, WorkflowDefinition.Json) : DBNull.Value);
            cmd.Parameters.AddWithValue("$dependsOnWorkflows", run.DependsOnWorkflows is { Length: > 0 } ? JsonSerializer.Serialize(run.DependsOnWorkflows, WorkflowDefinition.Json) : DBNull.Value);
        }
        cmd.Parameters.AddWithValue("$jobs", JsonSerializer.Serialize(run.Jobs, WorkflowDefinition.Json));
        if (cmd.ExecuteNonQuery() != 1) throw new WorkflowException("Workflow no longer exists.", true);
        // The dispatcher owns email after insertion. A concurrent delivery must survive Continue.
        foreach (var pause in run.Pauses ?? [])
        {
            using var step = connection.CreateCommand();
            step.Transaction = tx;
            step.CommandText = create
                ? "INSERT INTO workflow_pauses (run_id, card_id, status, email) VALUES ($id, $card, $status, $email);"
                // A pause that asks again also sends its email again (L2-286).
                : """
                  UPDATE workflow_pauses SET status = $status, decisions = $decisions, draft = CASE WHEN $status = 'Paused' THEN draft END,
                      email = CASE WHEN $status = 'Blocked' AND status <> 'Blocked' AND email <> 'Off' THEN 'Pending' ELSE email END
                  WHERE run_id = $id AND card_id = $card;
                  """;
            step.Parameters.AddWithValue("$id", run.Id.ToString());
            step.Parameters.AddWithValue("$card", pause.CardId);
            step.Parameters.AddWithValue("$status", pause.Status);
            if (create) step.Parameters.AddWithValue("$email", pause.Email);
            else step.Parameters.AddWithValue("$decisions", pause.Decisions is null ? DBNull.Value : JsonSerializer.Serialize(pause.Decisions, WorkflowDefinition.Json));
            step.ExecuteNonQuery();
        }
        foreach (var sub in run.SubRuns ?? [])
        {
            using var step = connection.CreateCommand();
            step.Transaction = tx;
            step.CommandText = create
                ? "INSERT INTO workflow_subruns (run_id, card_id, child_run_id, status, deferred) VALUES ($id, $card, $child, $status, $deferred);"
                : "UPDATE workflow_subruns SET child_run_id = $child, status = $status, deferred = $deferred WHERE run_id = $id AND card_id = $card;";
            step.Parameters.AddWithValue("$id", run.Id.ToString());
            step.Parameters.AddWithValue("$card", sub.CardId);
            step.Parameters.AddWithValue("$child", sub.RunId.ToString());
            step.Parameters.AddWithValue("$status", sub.Status);
            step.Parameters.AddWithValue("$deferred", sub.Deferred ? 1 : 0);
            step.ExecuteNonQuery();
        }
    }

    /// <summary>Keeps what a resume changed: the definition when a prompt was edited, and which job replaced which (L2-275).</summary>
    public static void SaveResumes(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE workflow_runs SET definition = $definition, resumes = $resumes WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", run.Id.ToString());
        cmd.Parameters.AddWithValue("$definition", JsonSerializer.Serialize(run.Definition, WorkflowDefinition.Json));
        cmd.Parameters.AddWithValue("$resumes", run.Resumes is null ? DBNull.Value : JsonSerializer.Serialize(run.Resumes, WorkflowDefinition.Json));
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// How many runs of this computer still have work going on (L2-280): a job queued or running, here
    /// or on a peer. A run that only waits for a person doesn't count.
    /// </summary>
    internal int Active()
    {
        using var connection = database.Open();
        // Usually nothing is active, so the runs aren't read at all.
        return Convert.ToInt32(NodeDatabase.Scalar(connection, """
            WITH active AS MATERIALIZED (
                SELECT job_id FROM jobs WHERE status IN ('Queued', 'Running') AND json_extract(state, '$.onHold') IS NULL AND json_extract(state, '$.draft.dedupKey') LIKE 'workflow:%'
            )
            SELECT COUNT(*) FROM (
                SELECT r.id FROM workflow_runs r, json_each(r.jobs) l
                WHERE EXISTS (SELECT 1 FROM active) AND json_extract(l.value, '$.jobId') IN (SELECT job_id FROM active)
                UNION
                SELECT g.run_id FROM workflow_generators g, json_each(g.tasks) t
                WHERE EXISTS (SELECT 1 FROM active) AND json_extract(t.value, '$.jobId') IN (SELECT job_id FROM active)
            );
            """));
    }

    internal void Unwatch(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE workflow_runs SET watched = 0 WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    internal List<Guid> Waiting()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT DISTINCT run_id FROM workflow_pauses WHERE status IN ('Blocked','Paused')
            UNION
            SELECT DISTINCT run_id FROM workflow_subruns
            WHERE status IN ('Blocked','Queued','Running','Paused','Needs review','Waiting')
            UNION
            SELECT id FROM workflow_runs WHERE watched = 1;
            """;
        using var reader = cmd.ExecuteReader();
        var runs = new List<Guid>();
        while (reader.Read()) runs.Add(Guid.Parse(reader.GetString(0)));
        return runs;
    }

    internal bool SubRunStatusDrifted(Guid runId, WorkflowSubRun[]? subRuns)
    {
        if (subRuns is null or { Length: 0 }) return false;
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT card_id, status, deferred FROM workflow_subruns WHERE run_id = $id;";
        cmd.Parameters.AddWithValue("$id", runId.ToString());
        using var reader = cmd.ExecuteReader();
        var stored = new Dictionary<int, (string Status, bool Deferred)>();
        while (reader.Read()) stored[reader.GetInt32(0)] = (reader.GetString(1), reader.GetInt32(2) != 0);
        return subRuns.Any(s => !stored.TryGetValue(s.CardId, out var row) || row.Status != s.Status || row.Deferred != s.Deferred);
    }

    internal Guid[] TerminalJobs(Guid runId)
    {
        var run = Get(runId);
        if (run is null) return [];
        var byCard = run.Definition.Cards.ToDictionary(c => c.Id);
        var referenced = run.Definition.Cards.SelectMany(c => c.After).ToHashSet();
        var leaves = run.Definition.Cards.Where(c => !referenced.Contains(c.Id)).ToArray();
        var jobByCard = run.Jobs.Where(j => j.Status != Skipped).ToDictionary(j => j.CardId, j => j.JobId);
        var subByCard = (run.SubRuns ?? []).ToDictionary(s => s.CardId, s => s);
        var result = new List<Guid>();
        var visited = new HashSet<int>();

        void Collect(int cardId)
        {
            if (!visited.Add(cardId) || !byCard.TryGetValue(cardId, out var card)) return;
            if (card.Kind == "workflow")
            {
                if (subByCard.TryGetValue(cardId, out var sub) && !sub.Deferred)
                {
                    var childLeaves = TerminalJobs(sub.RunId);
                    if (childLeaves.Length > 0) { result.AddRange(childLeaves); return; }
                }
                foreach (var prev in card.After) Collect(prev);
                return;
            }
            if (card.Kind == "pause")
            {
                foreach (var prev in card.After) Collect(prev);
                return;
            }
            if (jobByCard.TryGetValue(cardId, out var jobId))
            {
                var batch = run.TaskLists?.FirstOrDefault(b => b.ParentId == jobId);
                var generated = batch?.Jobs.Where(t => t.JobId is not null).Select(t => t.JobId!.Value).ToArray() ?? [];
                if (generated.Length > 0) result.AddRange(generated);
                else result.Add(jobId);
            }
        }

        foreach (var leaf in leaves) Collect(leaf.Id);
        return result.Distinct().Take(Jobs.JobDraftParser.MaxDependencies).ToArray();
    }

    // A repeat may hold only a branch with launch values expanded. Export the full original
    // graph, selecting its unexpanded source whenever it has parameters (L2-098 AC2).
    internal (WorkflowDefinition Definition, bool ReuseTitles)? OriginalDefinition(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(original.source, original.definition),
                   original.source IS NULL OR EXISTS (
                       SELECT 1 FROM workflow_templates WHERE definition = original.source
                   )
            FROM workflow_runs r
            JOIN workflow_runs original ON original.id = COALESCE(r.loop_id, r.id)
            WHERE r.id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        return (JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(0), WorkflowDefinition.Json)!,
            reader.GetBoolean(1));
    }

    public WorkflowRun? Get(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT r.definition, r.created_at, r.loop_id, r.source, r.jobs, r.parent_run_id, r.parent_card_id,
                (SELECT json_group_object(j.job_id, j.status)
                 FROM json_each(r.jobs) link JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')),
                (SELECT json_group_array(json_object('cardId', card_id, 'status', status, 'email', email, 'decisions', json(decisions)) ORDER BY card_id)
                 FROM workflow_pauses WHERE run_id = r.id),
                (SELECT json_group_array(json_object('cardId', card_id, 'runId', child_run_id, 'status', status, 'deferred', json(CASE WHEN deferred != 0 THEN 'true' ELSE 'false' END)) ORDER BY card_id)
                 FROM workflow_subruns WHERE run_id = r.id),
                r.resumes,
                (SELECT json_object('id', client_id, 'name', client_name) FROM workflow_run_clients WHERE run_id = COALESCE(r.loop_id, r.id)),
                r.inherited, r.template_id, r.wait_state, r.wait_reason, r.depends_on, r.depends_on_workflows
            FROM workflow_runs r WHERE r.id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        var definition = JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(0), WorkflowDefinition.Json)!;
        var created = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1));
        var schedule = reader.IsDBNull(2) ? null : schedules.Get(Guid.Parse(reader.GetString(2)));
        var source = reader.IsDBNull(3) ? null :
            JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(3), WorkflowDefinition.Json);
        var jobs = JsonSerializer.Deserialize<WorkflowJob[]>(reader.GetString(4), WorkflowDefinition.Json)!;
        var parentRunId = reader.IsDBNull(5) ? (Guid?)null : Guid.Parse(reader.GetString(5));
        var parentCardId = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6);
        var states = JsonSerializer.Deserialize<Dictionary<Guid, string>>(reader.GetString(7))!;
        var cards = definition.Cards.ToDictionary(c => c.Id);
        for (var i = 0; i < jobs.Length; i++)
            if (states.TryGetValue(jobs[i].JobId, out var status))
            {
                var card = cards.GetValueOrDefault(jobs[i].CardId);
                // The steps after a skipped one have gone on without it, so a late result can't change that.
                var skipped = card?.Continues == true && jobs[i].Status == Skipped;
                var spent = !skipped && status is "Queued" or "Running" && (card?.Continues == true || parentRunId is not null)
                    && Evaluation.Spent(LedgerStore.ReadEvents(connection, null, jobs[i].JobId));
                jobs[i] = jobs[i] with
                {
                    Status = skipped || spent && card?.Continues == true ? Skipped
                        : status != "Failed" || card is null ? status
                        : card.Continues ? Skipped : card.Repairs && !jobs[i].Repair ? Repairing : status,
                    Spent = spent,
                };
            }
        var pauses = JsonSerializer.Deserialize<WorkflowPause[]>(reader.GetString(8), WorkflowDefinition.Json)!;
        var subRuns = JsonSerializer.Deserialize<WorkflowSubRun[]>(reader.GetString(9), WorkflowDefinition.Json)!;
        if (subRuns.Length > 0)
        {
            for (var i = 0; i < subRuns.Length; i++)
            {
                var sub = subRuns[i];
                if (!sub.Deferred && Get(sub.RunId) is { } child)
                {
                    var without = cards.TryGetValue(sub.CardId, out var step) && step.Continues
                        && (sub.Status == Skipped || child.Status == "Failed" || child.Stuck);
                    subRuns[i] = sub with { Status = without ? Skipped : child.Status, Title = child.Definition.Title, Count = child.Count, Spent = child.Stuck };
                }
                else if (cards.TryGetValue(sub.CardId, out var card))
                    subRuns[i] = sub with { Title = card.Title };
            }
        }
        return new(id, definition, created, jobs, schedule, tasks.ForRun(id).Select(b => b.Present()).ToArray(),
            source, pauses.Length == 0 ? null : pauses, subRuns.Length == 0 ? null : subRuns, parentRunId, parentCardId,
            reader.IsDBNull(10) ? null : JsonSerializer.Deserialize<WorkflowResume[]>(reader.GetString(10), WorkflowDefinition.Json),
            reader.IsDBNull(11) ? null : JsonSerializer.Deserialize<WorkflowRunClient>(reader.GetString(11), WorkflowDefinition.Json))
        {
            Inherited = reader.IsDBNull(12) ? null : JsonSerializer.Deserialize<WorkflowInherited>(reader.GetString(12), WorkflowDefinition.Json),
            TemplateId = reader.IsDBNull(13) ? null : Guid.Parse(reader.GetString(13)),
            WaitState = reader.IsDBNull(14) ? null : reader.GetString(14),
            WaitReason = reader.IsDBNull(15) ? null : reader.GetString(15),
            DependsOn = reader.IsDBNull(16) ? null : JsonSerializer.Deserialize<Guid[]>(reader.GetString(16), WorkflowDefinition.Json),
            DependsOnWorkflows = reader.IsDBNull(17) ? null : JsonSerializer.Deserialize<Guid[]>(reader.GetString(17), WorkflowDefinition.Json),
        };
    }

    /// <summary>Every job of a run with its step, those of its task lists and nested runs included.</summary>
    internal static IEnumerable<(Guid JobId, int CardId, int? TaskNumber)> Members(WorkflowRun run, Func<Guid, WorkflowRun?> read)
    {
        foreach (var card in run.Jobs)
        {
            yield return (card.JobId, card.CardId, null);
            var batch = run.TaskLists?.FirstOrDefault(b => b.ParentId == card.JobId);
            if (batch is null) continue;
            for (var i = 0; i < batch.Jobs.Length; i++)
                if (batch.Jobs[i].JobId is { } child) yield return (child, card.CardId, i + 1);
        }
        foreach (var sub in run.SubRuns ?? [])
        {
            if (sub.Deferred || read(sub.RunId) is not { } childRun) continue;
            foreach (var member in Members(childRun, read))
                yield return (member.JobId, sub.CardId, member.TaskNumber);
        }
    }

    private bool HasAnyPause(WorkflowRun run) =>
        (run.Pauses?.Any(p => p.Status == "Paused") ?? false) ||
        (run.SubRuns?.Any(s => s.Status == "Paused" || (!s.Deferred && Get(s.RunId) is { } c && HasAnyPause(c))) ?? false);

    // Avoid shipping prompts or materialising every job draft to draw the recent list.
    public IReadOnlyList<WorkflowSummary> Recent(bool active = false)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            WITH latest AS (
                SELECT id FROM workflow_runs WHERE parent_run_id IS NULL ORDER BY created_at DESC LIMIT $limit
            ), included AS (
                SELECT id FROM latest
                UNION SELECT r.id FROM workflow_generators g JOIN workflow_runs r ON r.id = g.run_id WHERE g.state = 'Review' AND r.parent_run_id IS NULL
                UNION SELECT r.id FROM workflow_pauses p JOIN workflow_runs r ON r.id = p.run_id WHERE p.status = 'Paused' AND r.parent_run_id IS NULL
                UNION SELECT r.id FROM workflow_subruns s JOIN workflow_runs r ON r.id = s.run_id
                    WHERE s.status IN ('Paused', 'Needs review') AND r.parent_run_id IS NULL
            ), recent AS (
                SELECT r.id, r.title, r.created_at, r.jobs,
                    EXISTS (SELECT 1 FROM workflow_subruns s WHERE s.run_id = r.id)
                        OR instr(r.definition, '"onFailure":') > 0 AS has_subruns,
                    r.wait_state, COALESCE(json_extract(r.definition, '$.localOnly'), 0) AS local_only,
                    COALESCE(json_extract(r.definition, '$.externalOnly'), 0) AS external_only
                FROM included JOIN workflow_runs r USING(id)
            ), states(id, status, job_count) AS (
                SELECT r.id, COALESCE(j.status, json_extract(link.value, '$.status')), 1
                FROM recent r, json_each(r.jobs) link LEFT JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')
                UNION ALL
                SELECT r.id, p.status, 0 FROM recent r JOIN workflow_pauses p ON p.run_id = r.id
                UNION ALL
                SELECT r.id, s.status, 0 FROM recent r JOIN workflow_subruns s ON s.run_id = r.id
                UNION ALL
                SELECT r.id, CASE WHEN json_extract(t.value, '$.check') IS NULL THEN j.status
                             WHEN g.state = 'Auditing' AND j.status = 'Running' THEN 'Running'
                             ELSE 'Succeeded' END, 1
                FROM recent r JOIN workflow_generators g ON g.run_id = r.id,
                    json_each(g.tasks) t JOIN jobs j ON j.job_id = json_extract(t.value, '$.jobId')
                UNION ALL
                SELECT r.id, CASE WHEN g.state = 'Auditing' THEN 'Waiting' ELSE g.state END, 0 FROM recent r JOIN workflow_generators g ON g.run_id = r.id
                WHERE g.state IN ('Waiting','Review','Failed','Auditing','Cancelled')
            )
            SELECT r.id, r.title, r.created_at, SUM(s.job_count), group_concat(s.status), r.has_subruns, r.wait_state, r.local_only, r.external_only
            FROM recent r JOIN states s ON r.id = s.id GROUP BY r.id
            ORDER BY MAX(s.status = 'Paused' AND COALESCE(r.wait_state, '') <> 'Waiting') DESC,
                     MAX(s.status IN ('Review', 'Needs review') AND COALESCE(r.wait_state, '') <> 'Waiting') DESC,
                     r.created_at DESC;
            """;
        cmd.Parameters.AddWithValue("$limit", active ? -1 : 100);
        using var reader = cmd.ExecuteReader();
        var runs = new List<WorkflowSummary>();
        while (reader.Read())
        {
            var id = Guid.Parse(reader.GetString(0));
            var hasSubRuns = reader.GetBoolean(5);
            var waitState = reader.IsDBNull(6) ? null : reader.GetString(6);
            if (hasSubRuns && Get(id) is { } full)
            {
                runs.Add(new(id, full.Definition.Title, full.CreatedAt, full.Count, full.Status,
                    full.WaitState != "Waiting" && HasAnyPause(full), full.HasPendingWork) { LocalOnly = full.Definition.LocalOnly, ExternalOnly = full.Definition.ExternalOnly });
                continue;
            }
            var states = reader.GetString(4).Split(',');
            var status = waitState == "Waiting" ? "Blocked" : waitState == "Cancelled" ? "Cancelled" : StatusOf(states);
            var pending = waitState == "Waiting" || (waitState != "Cancelled" && states.Any(Pending));
            runs.Add(new(id, reader.GetString(1),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)), reader.GetInt32(3),
                status, waitState != "Waiting" && states.Contains("Paused"), pending) { LocalOnly = reader.GetBoolean(7), ExternalOnly = reader.GetBoolean(8) });
        }
        return runs
            .Where(r => !active || (r.HasPendingWork && r.Status is not ("Failed" or "Cancelled")))
            .OrderByDescending(r => r.HasPauses)
            .ThenByDescending(r => r.Status == "Needs review")
            .ThenByDescending(r => r.CreatedAt)
            .ToList();
    }
}

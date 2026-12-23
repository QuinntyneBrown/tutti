using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowJob(int CardId, Guid JobId, string Status = "Queued",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Deferred = false);
public sealed record WorkflowPause(int CardId, string Status, string Email);
public sealed record WorkflowSummary(Guid Id, string Title, DateTimeOffset CreatedAt, int Count, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPauses = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPendingWork = false);
public sealed record WorkflowRun(Guid Id, WorkflowDefinition Definition, DateTimeOffset CreatedAt, WorkflowJob[] Jobs,
    WorkflowSchedule? Schedule = null, WorkflowTaskBatch[]? TaskLists = null, WorkflowDefinition? Source = null,
    WorkflowPause[]? Pauses = null)
{
    private IEnumerable<WorkflowTaskItem> Children =>
        (TaskLists ?? []).SelectMany(b => b.Jobs).Where(t => t.JobId is not null);
    // A failed branch can mask another branch that is still running in the summary.
    private IEnumerable<string> States => Jobs.Select(j => j.Status)
        .Concat((TaskLists ?? []).SelectMany(b => b.Outcomes())).Concat((Pauses ?? []).Select(p => p.Status));
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasPendingWork => States.Any(WorkflowStore.Pending);

    public int Count => Jobs.Length + Children.Count();
    public string Status => WorkflowStore.StatusOf(States);
}

/// <summary>Local run definitions with job statuses read from the current ledger projection (L2-090).</summary>
public sealed class WorkflowStore(NodeDatabase database, WorkflowSchedules schedules, WorkflowTaskStore tasks)
{
    internal static bool Pending(string state) => state is "Queued" or "Blocked" or "Running" or "Paused" or "Waiting" or "Review";

    public static string StatusOf(IEnumerable<string> statuses)
    {
        var states = statuses.ToHashSet();
        if (states.Contains("Failed")) return "Failed";
        if (states.Contains("Paused")) return "Paused";
        if (states.Contains("Review")) return "Needs review";
        if (states.Contains("Running")) return "Running";
        if (states.Overlaps(["Queued", "Blocked", "Waiting"])) return "Queued";
        return states.Contains("Cancelled") ? "Cancelled" : "Succeeded";
    }

    public void Save(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run, bool create)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = create ? """
            INSERT INTO workflow_runs (id, title, created_at, definition, jobs, loop_id, source)
            VALUES ($id, $title, $created, $definition, $jobs, $loop, $source);
            """ : "UPDATE workflow_runs SET jobs = $jobs WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", run.Id.ToString());
        if (create)
        {
            cmd.Parameters.AddWithValue("$title", run.Definition.Title);
            cmd.Parameters.AddWithValue("$created", run.CreatedAt.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$definition", JsonSerializer.Serialize(run.Definition, WorkflowDefinition.Json));
            cmd.Parameters.AddWithValue("$source", run.Source is null ? DBNull.Value :
                JsonSerializer.Serialize(run.Source, WorkflowDefinition.Json));
            cmd.Parameters.AddWithValue("$loop", (object?)run.Schedule?.Id.ToString() ?? DBNull.Value);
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
                : "UPDATE workflow_pauses SET status = $status WHERE run_id = $id AND card_id = $card;";
            step.Parameters.AddWithValue("$id", run.Id.ToString());
            step.Parameters.AddWithValue("$card", pause.CardId);
            step.Parameters.AddWithValue("$status", pause.Status);
            if (create) step.Parameters.AddWithValue("$email", pause.Email);
            step.ExecuteNonQuery();
        }
    }

    internal List<Guid> Waiting()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT run_id FROM workflow_pauses WHERE status IN ('Blocked','Paused');";
        using var reader = cmd.ExecuteReader();
        var runs = new List<Guid>();
        while (reader.Read()) runs.Add(Guid.Parse(reader.GetString(0)));
        return runs;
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
            SELECT r.definition, r.created_at, r.loop_id, r.source, r.jobs,
                (SELECT json_group_object(j.job_id, j.status)
                 FROM json_each(r.jobs) link JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')),
                (SELECT json_group_array(json_object('cardId', card_id, 'status', status, 'email', email) ORDER BY card_id)
                 FROM workflow_pauses WHERE run_id = r.id)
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
        var states = JsonSerializer.Deserialize<Dictionary<Guid, string>>(reader.GetString(5))!;
        for (var i = 0; i < jobs.Length; i++)
            if (states.TryGetValue(jobs[i].JobId, out var status)) jobs[i] = jobs[i] with { Status = status };
        var pauses = JsonSerializer.Deserialize<WorkflowPause[]>(reader.GetString(6), WorkflowDefinition.Json)!;
        return new(id, definition, created, jobs, schedule, tasks.ForRun(id).Select(b => b.Present()).ToArray(),
            source, pauses.Length == 0 ? null : pauses);
    }

    // Avoid shipping prompts or materialising every job draft to draw the recent list.
    public IReadOnlyList<WorkflowSummary> Recent()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            WITH latest AS (
                SELECT id FROM workflow_runs ORDER BY created_at DESC LIMIT 100
            ), included AS (
                SELECT id FROM latest UNION SELECT run_id FROM workflow_generators WHERE state = 'Review'
                UNION SELECT run_id FROM workflow_pauses WHERE status = 'Paused'
            ), recent AS (
                SELECT r.id, r.title, r.created_at, r.jobs FROM included JOIN workflow_runs r USING(id)
            ), states(id, status, job_count) AS (
                SELECT r.id, COALESCE(j.status, json_extract(link.value, '$.status')), 1
                FROM recent r, json_each(r.jobs) link LEFT JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')
                UNION ALL
                SELECT r.id, p.status, 0 FROM recent r JOIN workflow_pauses p ON p.run_id = r.id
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
            SELECT r.id, r.title, r.created_at, SUM(s.job_count), group_concat(s.status)
            FROM recent r JOIN states s ON r.id = s.id GROUP BY r.id
            ORDER BY MAX(s.status = 'Paused') DESC, MAX(s.status = 'Review') DESC, r.created_at DESC;
            """;
        using var reader = cmd.ExecuteReader();
        var runs = new List<WorkflowSummary>();
        while (reader.Read())
        {
            var states = reader.GetString(4).Split(',');
            runs.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)), reader.GetInt32(3),
                StatusOf(states), states.Contains("Paused"), states.Any(Pending)));
        }
        return runs;
    }
}

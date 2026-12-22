using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowJob(int CardId, Guid JobId, string Status = "Queued");
public sealed record WorkflowSummary(Guid Id, string Title, DateTimeOffset CreatedAt, int Count, string Status);
public sealed record WorkflowRun(Guid Id, WorkflowDefinition Definition, DateTimeOffset CreatedAt, WorkflowJob[] Jobs,
    WorkflowSchedule? Schedule = null, WorkflowTaskBatch[]? TaskLists = null, WorkflowDefinition? Source = null)
{
    private IEnumerable<WorkflowTaskItem> Children =>
        (TaskLists ?? []).SelectMany(b => b.Jobs).Where(t => t.JobId is not null);
    // A failed branch can mask another branch that is still running in the summary.
    internal bool HasPendingWork => Jobs.Any(j => Active(j.Status)) || Children.Any(t => Active(t.Status))
        || (TaskLists ?? []).Any(b => b.State is "Waiting" or "Review" || b.Stage == "Auditing");

    private static bool Active(string? status) => status is "Queued" or "Blocked" or "Running";

    public int Count => Jobs.Length + Children.Count();
    public string Status => WorkflowStore.StatusOf(Jobs.Select(j => j.Status)
        .Concat((TaskLists ?? []).SelectMany(b => b.Outcomes())));
}

/// <summary>Local run definitions with job statuses read from the current ledger projection (L2-090).</summary>
public sealed class WorkflowStore(NodeDatabase database, WorkflowSchedules schedules, WorkflowTaskStore tasks)
{
    public static string StatusOf(IEnumerable<string> statuses)
    {
        var states = statuses.ToHashSet();
        if (states.Contains("Failed")) return "Failed";
        if (states.Contains("Review")) return "Needs review";
        if (states.Contains("Running")) return "Running";
        if (states.Overlaps(["Queued", "Blocked", "Waiting"])) return "Queued";
        return states.Contains("Cancelled") ? "Cancelled" : "Succeeded";
    }

    public void Insert(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO workflow_runs (id, title, created_at, definition, jobs, loop_id, source)
            VALUES ($id, $title, $created, $definition, $jobs, $loop, $source);
            """;
        cmd.Parameters.AddWithValue("$id", run.Id.ToString());
        cmd.Parameters.AddWithValue("$title", run.Definition.Title);
        cmd.Parameters.AddWithValue("$created", run.CreatedAt.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$definition", JsonSerializer.Serialize(run.Definition, WorkflowDefinition.Json));
        cmd.Parameters.AddWithValue("$source", run.Source is null ? DBNull.Value :
            JsonSerializer.Serialize(run.Source, WorkflowDefinition.Json));
        cmd.Parameters.AddWithValue("$loop", (object?)run.Schedule?.Id.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$jobs", JsonSerializer.Serialize(run.Jobs, WorkflowDefinition.Json));
        cmd.ExecuteNonQuery();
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
            SELECT r.definition, r.created_at, json_extract(link.value, '$.cardId'), j.job_id, j.status, r.loop_id, r.source
            FROM workflow_runs r, json_each(r.jobs) link
            JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')
            WHERE r.id = $id ORDER BY link.key;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        var definition = JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(0), WorkflowDefinition.Json)!;
        var created = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1));
        var schedule = reader.IsDBNull(5) ? null : schedules.Get(Guid.Parse(reader.GetString(5)));
        var source = reader.IsDBNull(6) ? null :
            JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(6), WorkflowDefinition.Json);
        var jobs = new List<WorkflowJob>();
        do
        {
            jobs.Add(new(reader.GetInt32(2), Guid.Parse(reader.GetString(3)), reader.GetString(4)));
        } while (reader.Read());
        return new(id, definition, created, jobs.ToArray(), schedule, tasks.ForRun(id).Select(b => b.Present()).ToArray(), source);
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
            ), recent AS (
                SELECT r.id, r.title, r.created_at, r.jobs FROM included JOIN workflow_runs r USING(id)
            ), states(id, status, job_count) AS (
                SELECT r.id, j.status, 1 FROM recent r, json_each(r.jobs) link
                JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')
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
            ORDER BY MAX(s.status = 'Review') DESC, r.created_at DESC;
            """;
        using var reader = cmd.ExecuteReader();
        var runs = new List<WorkflowSummary>();
        while (reader.Read())
            runs.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)), reader.GetInt32(3), StatusOf(reader.GetString(4).Split(','))));
        return runs;
    }
}

using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowJob(int CardId, Guid JobId, string Status = "Queued");
public sealed record WorkflowSummary(Guid Id, string Title, DateTimeOffset CreatedAt, int Count, string Status);
public sealed record WorkflowRun(Guid Id, WorkflowDefinition Definition, DateTimeOffset CreatedAt, WorkflowJob[] Jobs,
    WorkflowSchedule? Schedule = null)
{
    public string Status => WorkflowStore.StatusOf(Jobs.Select(j => j.Status));
}

/// <summary>Local run definitions with job statuses read from the current ledger projection (L2-090).</summary>
public sealed class WorkflowStore(NodeDatabase database, WorkflowSchedules schedules)
{
    public static string StatusOf(IEnumerable<string> statuses)
    {
        var states = statuses.ToHashSet();
        if (states.Contains("Running")) return "Running";
        if (states.Overlaps(["Queued", "Blocked"])) return "Queued";
        if (states.Contains("Failed")) return "Failed";
        return states.Contains("Cancelled") ? "Cancelled" : "Succeeded";
    }

    public void Insert(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO workflow_runs (id, title, created_at, definition, jobs, loop_id)
            VALUES ($id, $title, $created, $definition, $jobs, $loop);
            """;
        cmd.Parameters.AddWithValue("$id", run.Id.ToString());
        cmd.Parameters.AddWithValue("$title", run.Definition.Title);
        cmd.Parameters.AddWithValue("$created", run.CreatedAt.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$definition", JsonSerializer.Serialize(run.Definition, WorkflowDefinition.Json));
        cmd.Parameters.AddWithValue("$loop", (object?)run.Schedule?.Id.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$jobs", JsonSerializer.Serialize(run.Jobs, WorkflowDefinition.Json));
        cmd.ExecuteNonQuery();
    }

    public WorkflowRun? Get(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT r.definition, r.created_at, json_extract(link.value, '$.cardId'), j.job_id, j.status, r.loop_id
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
        var jobs = new List<WorkflowJob>();
        do
        {
            jobs.Add(new(reader.GetInt32(2), Guid.Parse(reader.GetString(3)), reader.GetString(4)));
        } while (reader.Read());
        return new(id, definition, created, jobs.ToArray(), schedule);
    }

    // Avoid shipping prompts or materialising every job draft to draw the recent list.
    public IReadOnlyList<WorkflowSummary> Recent()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT r.id, r.title, r.created_at, COUNT(*), group_concat(j.status)
            FROM (SELECT id, title, created_at, jobs FROM workflow_runs ORDER BY created_at DESC LIMIT 100) r,
                 json_each(r.jobs) link
            JOIN jobs j ON j.job_id = json_extract(link.value, '$.jobId')
            GROUP BY r.id ORDER BY r.created_at DESC;
            """;
        using var reader = cmd.ExecuteReader();
        var runs = new List<WorkflowSummary>();
        while (reader.Read())
            runs.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)), reader.GetInt32(3), StatusOf(reader.GetString(4).Split(','))));
        return runs;
    }
}

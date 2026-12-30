using System.Text.Json;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>What the owner did to a run (L2-269 AC2). A drawn pause is part of the workflow, so it is listed but not counted.</summary>
public static class InterventionKinds
{
    public const string Review = "review";
    public const string Retry = "retry";
    public const string Restart = "restart";
    public const string Resume = "resume";
    public const string Limit = "limit";
    public const string SignIn = "sign-in";
    public const string Message = "message";
    public const string DrawnPause = "drawn-pause";
}

/// <summary>Records each owner action on this node's runs, so a run can show how long it worked alone (L2-269).</summary>
public sealed class Interventions(NodeDatabase database, TimeProvider time, ILogger<Interventions> logger)
{
    /// <summary>
    /// Records one action. The run is found from <paramref name="jobId"/> when it isn't given; an action on a job
    /// outside any run is ignored, except a sign-in, which counts for this computer.
    /// </summary>
    public void Record(string kind, Guid? jobId = null, Guid? runId = null, int? cardId = null, string? note = null)
    {
        try
        {
            using var connection = database.Open();
            if (runId is null && jobId is { } job) runId = RunOf(connection, job);
            if (runId is null && kind != InterventionKinds.SignIn) return;
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO workflow_interventions (run_id, card_id, job_id, kind, at, note) VALUES ($run, $card, $job, $kind, $at, $note);
                """;
            cmd.Parameters.AddWithValue("$run", (object?)runId?.ToString() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$card", (object?)cardId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$job", (object?)jobId?.ToString() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$kind", kind);
            cmd.Parameters.AddWithValue("$at", time.GetUtcNow().ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$note", (object?)note ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }
        // The owner's action already took effect; a lost count must not undo or fail it.
        catch (Microsoft.Data.Sqlite.SqliteException ex) { logger.LogWarning(ex, "Could not record a {Kind} intervention", kind); }
    }

    /// <summary>The run a job belongs to, following retries back to the job the run started.</summary>
    private static Guid? RunOf(Microsoft.Data.Sqlite.SqliteConnection connection, Guid jobId)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            WITH RECURSIVE chain(id) AS (
                VALUES ($job)
                UNION SELECT json_extract(j.state, '$.retryOf') FROM chain c JOIN jobs j ON j.job_id = c.id
                WHERE json_extract(j.state, '$.retryOf') IS NOT NULL
            )
            SELECT r.id FROM workflow_runs r, json_each(r.jobs) l WHERE json_extract(l.value, '$.jobId') IN (SELECT id FROM chain)
            UNION ALL
            SELECT g.run_id FROM workflow_generators g, json_each(g.tasks) t
            WHERE json_extract(t.value, '$.jobId') IN (SELECT id FROM chain)
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$job", jobId.ToString());
        return cmd.ExecuteScalar() is string id ? Guid.Parse(id) : null;
    }

    /// <summary>The newest earlier run of the same definition that nobody has restarted yet.</summary>
    internal Guid? FailedRunOf(WorkflowDefinition definition)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id FROM workflow_runs r WHERE r.definition = $d AND r.parent_run_id IS NULL
              AND NOT EXISTS (SELECT 1 FROM workflow_interventions i WHERE i.run_id = r.id AND i.kind = 'restart')
            ORDER BY r.created_at DESC LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$d", JsonSerializer.Serialize(definition, WorkflowDefinition.Json));
        return cmd.ExecuteScalar() is string id ? Guid.Parse(id) : null;
    }
}

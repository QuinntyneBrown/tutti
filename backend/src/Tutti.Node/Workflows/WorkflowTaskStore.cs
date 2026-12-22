using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowTaskItem(string Title, string Kind, string Prompt, Guid? JobId = null, string? Status = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? After = null);
public sealed record WorkflowTaskBatch(int CardId, Guid ParentId, string State, WorkflowTaskItem[] Tasks);

/// <summary>One generator per card and run, registered and dispatched alongside ledger events (L2-093).</summary>
public sealed class WorkflowTaskStore(NodeDatabase database)
{
    public static void Register(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run)
    {
        foreach (var card in run.Definition.Cards.Where(c => c.Generation is not null))
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO workflow_generators(parent_id, run_id, card_id, mode)
                VALUES ($parent, $run, $card, $mode);
                """;
            cmd.Parameters.AddWithValue("$parent", run.Jobs.Single(j => j.CardId == card.Id).JobId.ToString());
            cmd.Parameters.AddWithValue("$run", run.Id.ToString());
            cmd.Parameters.AddWithValue("$card", card.Id);
            cmd.Parameters.AddWithValue("$mode", card.Generation!);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<(WorkflowTaskBatch Batch, string Mode)> Ready()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT g.card_id, g.parent_id, g.mode FROM workflow_generators g
            JOIN jobs j ON j.job_id = g.parent_id
            WHERE g.state = 'Waiting' AND j.status IN ('Succeeded','Failed','Cancelled');
            """;
        using var reader = cmd.ExecuteReader();
        var ready = new List<(WorkflowTaskBatch, string)>();
        while (reader.Read())
            ready.Add((new(reader.GetInt32(0), Guid.Parse(reader.GetString(1)), "Waiting", []), reader.GetString(2)));
        return ready;
    }

    public WorkflowTaskBatch[] ForRun(Guid id, int? cardId = null)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT g.card_id, g.parent_id, g.state, g.tasks,
                (SELECT json_group_object(j.job_id, j.status) FROM json_each(g.tasks) t
                 JOIN jobs j ON j.job_id = json_extract(t.value, '$.jobId'))
            FROM workflow_generators g WHERE g.run_id = $id AND ($card IS NULL OR g.card_id = $card)
            ORDER BY g.card_id;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$card", (object?)cardId ?? DBNull.Value);
        using var reader = cmd.ExecuteReader();
        var lists = new List<WorkflowTaskBatch>();
        while (reader.Read())
        {
            var items = JsonSerializer.Deserialize<WorkflowTaskItem[]>(reader.GetString(3), WorkflowDefinition.Json)!;
            var states = JsonSerializer.Deserialize<Dictionary<Guid, string>>(reader.GetString(4))!;
            for (var i = 0; i < items.Length; i++)
                if (items[i].JobId is { } jobId) items[i] = items[i] with { Status = states.GetValueOrDefault(jobId) };
            lists.Add(new(reader.GetInt32(0), Guid.Parse(reader.GetString(1)), reader.GetString(2), items));
        }
        return lists.ToArray();
    }

    public void Transition(WorkflowTaskBatch batch, string state, WorkflowTaskItem[]? tasks = null)
    {
        using var connection = database.Open();
        Transition(connection, null, batch, state, tasks ?? []);
    }

    public static void Transition(SqliteConnection connection, SqliteTransaction? tx, WorkflowTaskBatch batch,
        string state, WorkflowTaskItem[] tasks)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE workflow_generators SET state = $state, tasks = $tasks
            WHERE parent_id = $parent AND state = $previous;
            """;
        cmd.Parameters.AddWithValue("$parent", batch.ParentId.ToString());
        cmd.Parameters.AddWithValue("$previous", batch.State);
        cmd.Parameters.AddWithValue("$state", state);
        cmd.Parameters.AddWithValue("$tasks", JsonSerializer.Serialize(tasks, WorkflowDefinition.Json));
        if (cmd.ExecuteNonQuery() != 1) throw new WorkflowException("The task list has changed.", conflict: true);
    }
}

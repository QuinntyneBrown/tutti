using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowCheck(string Step, int Attempt = 1, string? Outcome = null,
    string? Feedback = null, Guid? Submission = null, bool Hold = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Commit = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Because = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);
public sealed record WorkflowTaskItem(string Title, string Prompt, Guid? JobId = null, string? Status = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? After = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowCheck? Check = null);
public sealed record WorkflowTaskBatch(int CardId, Guid ParentId, string State, WorkflowTaskItem[] Tasks,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowTaskItem[]? History = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Stage = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowTaskItem[]? Held = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowRelease[]? Releases = null)
{
    internal WorkflowTaskItem[] Jobs => History ?? Tasks;

    // The editor already has a review view and a linked job list. Show only actionable
    // requests at a checkpoint, and keep every prior job available to artifact callers.
    internal WorkflowTaskBatch Present()
    {
        if (Tasks.FirstOrDefault()?.Check is null) return this;
        var issued = Tasks.Where(t => t.JobId is not null).ToArray();
        if (State == "Review" && issued.Length > 0)
            return this with
            {
                Stage = State, History = issued,
                Tasks = Waiting()
            };
        if (State == "Review") return this with { Stage = State };
        return this with { State = State is "Auditing" or "Verified" ? "Queued" : State, Stage = State, Tasks = issued,
            Held = State == "Auditing" && Waiting() is { Length: > 0 } held ? held : null };

        // What needs the owner. In a list that still works on other tasks these are shown apart (L2-277 AC3).
        WorkflowTaskItem[] Waiting() => Tasks.Where(t => t.Check!.Hold && t.JobId is null)
            .Select(t => t with { Prompt = t.Prompt + "\n\n" + t.Check!.Feedback }).ToArray();
    }

    internal IEnumerable<string> Outcomes()
    {
        if (Stage is not null)
        {
            // Rejected attempts remain visible but cannot permanently fail a corrected run.
            yield return Stage == "Auditing" ? (Jobs.Any(t => t.Status == "Running") ? "Running" : "Queued") : Stage;
            yield break;
        }
        if (State != "Queued") yield return State;
        foreach (var item in Jobs)
            if (item.JobId is not null) yield return item.Status ?? "Queued";
    }
}

/// <summary>One generator per card and run, registered and dispatched alongside ledger events (L2-093).</summary>
public sealed class WorkflowTaskStore(NodeDatabase database)
{
    public static void Register(SqliteConnection connection, SqliteTransaction tx, WorkflowRun run, HashSet<Guid> released)
    {
        foreach (var card in run.Definition.Cards.Where(c => c.Generation is not null))
        {
            var parent = run.Jobs.Single(j => j.CardId == card.Id).JobId;
            if (!released.Contains(parent)) continue;
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO workflow_generators(parent_id, run_id, card_id, mode)
                VALUES ($parent, $run, $card, $mode);
                """;
            cmd.Parameters.AddWithValue("$parent", parent.ToString());
            cmd.Parameters.AddWithValue("$run", run.Id.ToString());
            cmd.Parameters.AddWithValue("$card", card.Id);
            cmd.Parameters.AddWithValue("$mode", card.Generation!);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Forgets the list of a job that runs again; the new job gets its own (L2-275).</summary>
    public static void Drop(SqliteConnection connection, SqliteTransaction tx, Guid parent)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM workflow_generators WHERE parent_id = $parent;";
        cmd.Parameters.AddWithValue("$parent", parent.ToString());
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<(Guid RunId, WorkflowTaskBatch Batch, string Mode)> Ready()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT g.card_id, g.parent_id, g.mode, g.run_id FROM workflow_generators g
            JOIN jobs j ON j.job_id = g.parent_id
            WHERE g.state = 'Waiting' AND j.status IN ('Succeeded','Failed','Cancelled');
            """;
        using var reader = cmd.ExecuteReader();
        var ready = new List<(Guid, WorkflowTaskBatch, string)>();
        while (reader.Read())
            ready.Add((Guid.Parse(reader.GetString(3)), new(reader.GetInt32(0), Guid.Parse(reader.GetString(1)), "Waiting", []), reader.GetString(2)));
        return ready;
    }

    // Read only active batches with a new terminal attempt. A restart picks up the same query.
    public IReadOnlyList<(Guid RunId, int CardId)> AwaitingChecks()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT g.run_id, g.card_id FROM workflow_generators g
            WHERE g.state = 'Auditing' AND (EXISTS (
                SELECT 1 FROM json_each(g.tasks) t
                JOIN jobs j ON j.job_id = json_extract(t.value, '$.jobId')
                WHERE json_extract(t.value, '$.check.outcome') IS NULL
                  AND j.status IN ('Succeeded','Failed','Cancelled')
            ) OR EXISTS (
                -- A change that waits for another one to be merged (L2-278).
                SELECT 1 FROM json_each(g.tasks) t
                WHERE json_extract(t.value, '$.check.step') = 'integrate'
                  AND json_extract(t.value, '$.jobId') IS NULL AND NOT json_extract(t.value, '$.check.hold')
            ));
            """;
        using var reader = cmd.ExecuteReader();
        var result = new List<(Guid, int)>();
        while (reader.Read()) result.Add((Guid.Parse(reader.GetString(0)), reader.GetInt32(1)));
        return result;
    }

    /// <summary>The planning jobs whose changes are being merged right now (L2-278 AC2).</summary>
    public IReadOnlyList<Guid> Integrating()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT DISTINCT g.parent_id FROM workflow_generators g, json_each(g.tasks) t
            JOIN jobs j ON j.job_id = json_extract(t.value, '$.jobId')
            WHERE g.state = 'Auditing' AND json_extract(t.value, '$.check.step') = 'integrate'
              AND json_extract(t.value, '$.check.outcome') IS NULL;
            """;
        using var reader = cmd.ExecuteReader();
        var parents = new List<Guid>();
        while (reader.Read()) parents.Add(Guid.Parse(reader.GetString(0)));
        return parents;
    }

    // L2-335 AC5. Only the persisted task contract accepts the retired pre-L2-309 field.
    private static readonly JsonSerializerOptions StoredTasks = new(WorkflowDefinition.Json)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { info =>
            {
                if (info.Type != typeof(WorkflowTaskItem)) return;
                var kind = info.CreateJsonPropertyInfo(typeof(string), "kind");
                kind.Set = static (_, _) => { };
                info.Properties.Add(kind);
            } }
        }
    };

    internal sealed class InvalidTasksException(JsonException cause) : JsonException("Invalid workflow_generators.tasks", cause);

    private static WorkflowTaskItem[] ReadTasks(string json)
    {
        try
        {
            var tasks = JsonSerializer.Deserialize<WorkflowTaskItem[]>(json, StoredTasks);
            if (tasks is null || tasks.Any(t => t is null)) throw new JsonException();
            return tasks;
        }
        catch (JsonException ex) { throw new InvalidTasksException(ex); }
    }

    public WorkflowTaskBatch[] ForRun(Guid id, int? cardId = null)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT g.card_id, g.parent_id, g.state, g.tasks,
                (SELECT json_group_object(j.job_id, j.status)
                 FROM json_each(CASE WHEN json_valid(g.tasks) THEN g.tasks ELSE '[]' END) t
                 JOIN jobs j ON j.job_id = json_extract(t.value, '$.jobId')),
                g.releases
            FROM workflow_generators g WHERE g.run_id = $id AND ($card IS NULL OR g.card_id = $card)
            ORDER BY g.card_id;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$card", (object?)cardId ?? DBNull.Value);
        using var reader = cmd.ExecuteReader();
        var lists = new List<WorkflowTaskBatch>();
        while (reader.Read())
        {
            var items = ReadTasks(reader.GetString(3));
            var states = JsonSerializer.Deserialize<Dictionary<Guid, string>>(reader.GetString(4))!;
            for (var i = 0; i < items.Length; i++)
                if (items[i].JobId is { } jobId) items[i] = items[i] with { Status = states.GetValueOrDefault(jobId) };
            lists.Add(new(reader.GetInt32(0), Guid.Parse(reader.GetString(1)), reader.GetString(2), items)
            {
                Releases = JsonSerializer.Deserialize<WorkflowRelease[]>(reader.GetString(5), WorkflowDefinition.Json) is { Length: > 0 } releases ? releases : null,
            });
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
            UPDATE workflow_generators SET state = $state, tasks = $tasks, releases = $releases
            WHERE parent_id = $parent AND state = $previous;
            """;
        cmd.Parameters.AddWithValue("$parent", batch.ParentId.ToString());
        cmd.Parameters.AddWithValue("$previous", batch.State);
        cmd.Parameters.AddWithValue("$state", state);
        cmd.Parameters.AddWithValue("$releases", JsonSerializer.Serialize(batch.Releases ?? [], WorkflowDefinition.Json));
        cmd.Parameters.AddWithValue("$tasks", JsonSerializer.Serialize(tasks, WorkflowDefinition.Json));
        if (cmd.ExecuteNonQuery() != 1) throw new WorkflowException("The task list has changed.", conflict: true);
    }
}

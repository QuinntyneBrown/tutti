using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record ScheduleSummary(Guid Id, string Title, string Kind, DateTimeOffset NextAt,
    int? EverySeconds, string? WeeklyZone, Guid? LastId,
    string? MonthlyZone = null, string? MonthlyRule = null);

public sealed record PendingWork(Guid Id, long Deadline, Guid? LastId, ScheduleRequest Request)
{
    public void Advance(SqliteConnection connection, SqliteTransaction? tx, DateTimeOffset now, Guid? lastId)
    {
        var next = Request.Next(now);
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = next is null
            ? "DELETE FROM work_schedules WHERE id=$id AND next_ticks=$due"
            : "UPDATE work_schedules SET next_ticks=$next,last_id=$last WHERE id=$id AND next_ticks=$due";
        cmd.Parameters.AddWithValue("$id", Id.ToString());
        cmd.Parameters.AddWithValue("$due", Deadline);
        if (next.HasValue)
        {
            cmd.Parameters.AddWithValue("$next", next.Value.UtcTicks);
            cmd.Parameters.AddWithValue("$last", lastId!.Value.ToString());
        }
        if (cmd.ExecuteNonQuery() != 1) throw new WorkflowException("Schedule stopped or already processed.", true);
    }
}

public sealed class WorkSchedules(NodeDatabase database, CurrentFactory factory, WorkflowTemplates templates, TimeProvider time)
{
    public ScheduleSummary Create(ScheduleRequest request)
    {
        var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", true);
        var start = request.Start();
        var title = request.Validate();
        if (request.Definition is { } steps) request = request with { Definition = templates.Mark(steps) }; // L2-289
        var kind = request.Definition is not null ? "workflow" : "job";
        var id = Guid.NewGuid();
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", true);
        if (start <= time.GetUtcNow()) throw new WorkflowException("Choose a future start time.");
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO work_schedules(id,title,kind,next_ticks,every_seconds,weekly_zone,monthly_zone,monthly_rule,request)
            VALUES ($id,$title,$kind,$next,$seconds,$zone,$monthlyZone,$monthlyRule,$request)
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$title", title);
        cmd.Parameters.AddWithValue("$kind", kind);
        cmd.Parameters.AddWithValue("$next", start.UtcTicks);
        cmd.Parameters.AddWithValue("$seconds", (object?)request.EverySeconds ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$zone", (object?)request.WeeklyZone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$monthlyZone", (object?)request.MonthlyZone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$monthlyRule", (object?)request.MonthlyRule ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$request", JsonSerializer.Serialize(request, WorkflowDefinition.Json));
        cmd.ExecuteNonQuery();
        tx.Commit();
        return new(id, title, kind, start, request.EverySeconds, request.WeeklyZone, null, request.MonthlyZone, request.MonthlyRule);
    }

    public List<ScheduleSummary> List()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id,title,kind,next_ticks,every_seconds,weekly_zone,last_id,monthly_zone,monthly_rule
            FROM work_schedules ORDER BY next_ticks,id
            """;
        using var reader = cmd.ExecuteReader();
        var entries = new List<ScheduleSummary>();
        while (reader.Read())
            entries.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
                new(reader.GetInt64(3), TimeSpan.Zero), reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetGuid(6),
                reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8)));
        return entries;
    }

    public List<PendingWork> Due(DateTimeOffset now, int limit = 32)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id,next_ticks,last_id,request FROM work_schedules
            WHERE next_ticks <= $now ORDER BY next_ticks,id LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$limit", limit);
        cmd.Parameters.AddWithValue("$now", now.UtcTicks);
        using var reader = cmd.ExecuteReader();
        var due = new List<PendingWork>();
        while (reader.Read())
            due.Add(new(reader.GetGuid(0), reader.GetInt64(1), reader.IsDBNull(2) ? null : reader.GetGuid(2),
                JsonSerializer.Deserialize<ScheduleRequest>(reader.GetString(3), WorkflowDefinition.Json)!));
        return due;
    }

    public void Skip(PendingWork work, DateTimeOffset now)
    {
        using var connection = database.Open();
        work.Advance(connection, null, now, work.LastId);
    }

    public bool Stop(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM work_schedules WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return cmd.ExecuteNonQuery() == 1;
    }
}

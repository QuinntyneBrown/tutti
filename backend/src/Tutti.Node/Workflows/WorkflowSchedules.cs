using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

// The schedule ID is the ID of its original run. A template never has a schedule.
public sealed record WorkflowSchedule(Guid Id, string Title, Guid LastRunId, int Seconds, DateTimeOffset NextAt, bool Stopped = false)
{
    public WorkflowSchedule Advance(DateTimeOffset now)
    {
        // Stay on the original cadence even when a machine was asleep for several ticks.
        var periods = (now - NextAt).Ticks / TimeSpan.FromSeconds(Seconds).Ticks + 1;
        return this with { NextAt = NextAt.AddSeconds(periods * Seconds) };
    }
}

public sealed class WorkflowSchedules(NodeDatabase database)
{
    public WorkflowSchedule? Get(Guid id) => Read("l.id = $key", id.ToString()).SingleOrDefault();

    public IReadOnlyList<WorkflowSchedule> Active(DateTimeOffset? due = null) => due is null
        ? Read("l.stopped = 0") : Read("l.stopped = 0 AND l.next_at <= $key", due.Value.ToUnixTimeMilliseconds());

    private IReadOnlyList<WorkflowSchedule> Read(string filter, object? key = null)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT l.id, r.title, l.last_run_id, l.seconds, l.next_at, l.stopped
            FROM workflow_loops l JOIN workflow_runs r ON r.id = l.id
            WHERE {filter} ORDER BY l.next_at, l.id;
            """;
        if (key is not null) cmd.Parameters.AddWithValue("$key", key);
        using var reader = cmd.ExecuteReader();
        var schedules = new List<WorkflowSchedule>();
        while (reader.Read())
            schedules.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1), Guid.Parse(reader.GetString(2)),
                reader.GetInt32(3), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(4)), reader.GetBoolean(5)));
        return schedules;
    }

    public static void Save(SqliteConnection connection, SqliteTransaction tx, WorkflowSchedule schedule)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = schedule.LastRunId == schedule.Id
            ? "INSERT INTO workflow_loops (id, last_run_id, seconds, next_at) VALUES ($id, $last, $seconds, $next);"
            : "UPDATE workflow_loops SET last_run_id = $last, next_at = $next WHERE id = $id AND stopped = 0;";
        cmd.Parameters.AddWithValue("$id", schedule.Id.ToString());
        cmd.Parameters.AddWithValue("$last", schedule.LastRunId.ToString());
        cmd.Parameters.AddWithValue("$seconds", schedule.Seconds);
        cmd.Parameters.AddWithValue("$next", schedule.NextAt.ToUnixTimeMilliseconds());
        if (cmd.ExecuteNonQuery() != 1) throw new WorkflowException("This loop was stopped.", conflict: true);
    }

    public void Skip(WorkflowSchedule schedule)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE workflow_loops SET next_at = $next WHERE id = $id AND stopped = 0;";
        cmd.Parameters.AddWithValue("$id", schedule.Id.ToString());
        cmd.Parameters.AddWithValue("$next", schedule.NextAt.ToUnixTimeMilliseconds());
        cmd.ExecuteNonQuery();
    }

    public bool Stop(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE workflow_loops SET stopped = 1 WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return cmd.ExecuteNonQuery() == 1;
    }
}

/// <summary>Only the originating computer schedules repeats. No browser connection is needed.</summary>
public sealed class WorkflowScheduler(WorkflowService service, WorkflowReports reports, WorkflowChaining chaining, Ledger.LedgerStore ledger, WorkflowEvents events, TimeProvider time, CurrentFactory factory, NodeHealth health,
    ILogger<WorkflowScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        void OnJobChanged(Ledger.JobState _) => service.Wake();
        chaining.WakeScheduler = service.Wake;
        ledger.JobChanged += OnJobChanged;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (health.CanJoinMesh && factory.Membership is not null)
                {
                    try { service.Tick(); }
                    catch (Exception ex) { logger.LogWarning(ex, "Could not check workflow deadlines"); }
                    try { reports.Tick(); }
                    catch (Exception ex) { logger.LogWarning(ex, "Could not refresh workflow reports"); }
                    try { events.Tick(); }
                    catch (Exception ex) { logger.LogWarning(ex, "Could not check what to tell the owner about workflows"); }
                }
                using var delayCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                var delay = Task.Delay(TimeSpan.FromSeconds(2), time, delayCts.Token);
                var wake = service.WaitAsync(delayCts.Token);
                await Task.WhenAny(delay, wake);
                await delayCts.CancelAsync();
            }
        }
        finally
        {
            ledger.JobChanged -= OnJobChanged;
            chaining.WakeScheduler = null;
        }
    }
}

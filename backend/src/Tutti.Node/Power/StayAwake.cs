using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Settings;
using Tutti.Node.Storage;
using Tutti.Node.Worker;
using Tutti.Node.Workflows;

namespace Tutti.Node.Power;

/// <summary>
/// Whether idle sleep is held now, and for what (L2-280). <see cref="Reason"/> is set when there is work but no hold:
/// <c>off</c>, <c>battery</c> or <c>unavailable</c>.
/// </summary>
public sealed record AwakeState(bool Held, int Jobs, int Workflows, string? Reason = null, int? Charge = null)
{
    public static readonly AwakeState Idle = new(false, 0, 0);
}

/// <summary>
/// Holds the computer awake while it runs a job or coordinates a workflow (L2-280), and records the gap when it slept
/// anyway. It looks every <see cref="Tick"/>, so a hold ends well within a minute of the work.
/// </summary>
public sealed class StayAwake(ISleepBlocker blocker, IPowerSource power, JobWorker worker, WorkflowStore workflows, NodeSettingsStore settings,
    LedgerStore store, LocalLedger ledger, NodeDatabase database, IRealtimeNotifier realtime, TimeProvider time, ILogger<StayAwake> logger)
    : BackgroundService
{
    public static readonly TimeSpan Tick = TimeSpan.FromSeconds(15);

    /// <summary>A gap this long between two looks means the computer slept.</summary>
    public static readonly TimeSpan Slept = TimeSpan.FromSeconds(75);

    private volatile AwakeState _state = AwakeState.Idle;
    public AwakeState State => _state;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            for (var last = time.GetUtcNow(); ; last = time.GetUtcNow())
            {
                Safely(Look);
                await Task.Delay(Tick, time, ct);
                var now = time.GetUtcNow();
                if (now - last > Slept) Safely(() => RecordGap(last, now));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally { Safely(blocker.Release); }
    }

    private void Safely(Action action)
    {
        try { action(); }
        catch (Exception ex) { logger.LogWarning(ex, "Could not keep the computer awake while work remains"); }
    }

    internal void Look()
    {
        var jobs = worker.RunningCount;
        var runs = workflows.Active();
        var next = Decide(jobs, runs);
        if (next.Held)
        {
            if (!blocker.Hold()) next = next with { Held = false, Reason = "unavailable" };
        }
        else blocker.Release();
        if (next == _state) return;
        if (next.Held != _state.Held)
            logger.LogInformation("Idle sleep is {State}: {Jobs} running jobs, {Workflows} active workflows", next.Held ? "held" : "allowed", jobs, runs);
        _state = next;
        realtime.Publish(["node"]);
    }

    private AwakeState Decide(int jobs, int runs)
    {
        if (jobs + runs == 0) return AwakeState.Idle;
        var current = settings.Current;
        if (!current.StayAwake) return new(false, jobs, runs, "off");
        var reading = power.Read();
        return reading.OnBattery && reading.Charge is { } charge && charge <= current.StayAwakeAbove
            ? new(false, jobs, runs, "battery", charge)
            : new(true, jobs, runs);
    }

    /// <summary>Notes the gap for this computer's runs, and on each job it was running, where every computer sees it.</summary>
    private void RecordGap(DateTimeOffset from, DateTimeOffset to)
    {
        logger.LogWarning("This computer slept from {From:o} to {To:o}", from, to);
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "INSERT INTO sleep_gaps (started, ended) VALUES ($from, $to);";
            cmd.Parameters.AddWithValue("$from", from.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$to", to.ToUnixTimeMilliseconds());
            cmd.ExecuteNonQuery();
        }
        foreach (var id in worker.RunningJobIds)
            if (store.GetJob(id) is { Status: JobStatus.Running } job && job.Node == ledger.NodeId)
                ledger.Record(new JobHeartbeat { JobId = id, Node = ledger.NodeId, SleptMs = (long)(to - from).TotalMilliseconds });
    }
}

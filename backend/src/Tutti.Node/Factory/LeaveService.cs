using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;

namespace Tutti.Node.Factory;

public enum RunningJobsMode { Requeue, Cancel }

public sealed record LeaveResult(bool NotMember, IReadOnlyList<Guid> Requeued, IReadOnlyList<Guid> Cancelled);

/// <summary>
/// Leaves the factory (L2-006), in an order that keeps peers informed: stop the runs and record their requeue or
/// cancel, publish those events, forget the factory (presence then sends Leave), and clear the ledger.
/// </summary>
public sealed class LeaveService(
    CurrentFactory current,
    FactoryService factories,
    JobWorker worker,
    LedgerReplicator replicator,
    LedgerStore store,
    LocalLedger ledger,
    IRealtimeNotifier realtime,
    ILogger<LeaveService> logger)
{
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(2);
    private const string Reason = "This computer left the factory";

    public async Task<LeaveResult> LeaveAsync(RunningJobsMode mode, CancellationToken cancellationToken)
    {
        if (current.Membership is null) return new(true, [], []);

        using var hold = worker.Hold(); // claim nothing new while leaving
        var self = ledger.NodeId;
        var stopped = await worker.StopAllAsync(jobId => mode == RunningJobsMode.Requeue
            ? new JobRequeued { JobId = jobId, Node = self, Reason = Reason, ConsumesAttempt = false } // L2-006 AC2
            : new JobCancelled { JobId = jobId, Reason = Reason }, StopTimeout);

        if (!await replicator.FlushAsync(FlushTimeout))
            logger.LogWarning("Not every ledger event reached the peers before leaving; anti-entropy cannot repair it now");

        await factories.LeaveAsync(cancellationToken);
        store.ClearAll();
        realtime.Publish(["jobs", "factory"]);
        logger.LogInformation("Left the factory; {Count} running jobs were {Mode}", stopped.Count, mode == RunningJobsMode.Requeue ? "requeued" : "cancelled");

        return mode == RunningJobsMode.Requeue ? new(false, stopped, []) : new(false, [], stopped);
    }
}

using Tutti.Node.Ledger;
using Tutti.Node.Worker;

namespace Tutti.Node.Hosting;

/// <summary>
/// L2-041 AC2: the graceful stop. Registered after every other hosted service, so the host stops it first: it stops
/// claiming, waits up to <see cref="ServiceOptions.StopGrace"/> for the running jobs to finish, then stops the agents
/// still running and requeues their jobs (<c>JobRequeued</c>, reason <see cref="StoppingReason"/>, no attempt used),
/// and hands those events to replication. The services stopped after it then send <c>Leave</c> (presence) and close
/// storage, and the process exits with code 0.
/// </summary>
public sealed class NodeShutdown(
    JobWorker worker,
    LocalLedger ledger,
    LedgerReplicator replicator,
    ServiceOptions options,
    TimeProvider time,
    ILogger<NodeShutdown> logger) : IHostedService
{
    public const string StoppingReason = "node-stopping";
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(2);
    private bool _abandoned;

    /// <summary>Makes the next stop behave like a crash: nothing is waited for or recorded (tests of L2-026 use it).</summary>
    public void Abandon() => _abandoned = true;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_abandoned) return;
        var hold = worker.Hold(); // never released: this process claims nothing more
        var running = worker.RunningJobIds.Count;
        if (running == 0) return;

        var grace = options.StopGrace;
        logger.LogInformation("Stopping: waiting up to {Grace} s for {Count} running job{Plural}",
            grace.TotalSeconds, running, running == 1 ? "" : "s");
        try { await worker.WaitForIdleAsync(grace, time, cancellationToken); }
        catch (OperationCanceledException) { } // the host's own shutdown timeout: requeue now

        try
        {
            var self = ledger.NodeId;
            var stopped = await worker.StopAllAsync(
                id => new JobRequeued { JobId = id, Node = self, Reason = StoppingReason, ConsumesAttempt = false }, StopTimeout);
            if (stopped.Count > 0)
            {
                logger.LogInformation("Stopping: requeued {Count} job{Plural} still running after {Grace} s",
                    stopped.Count, stopped.Count == 1 ? "" : "s", grace.TotalSeconds);
                if (!await replicator.FlushAsync(FlushTimeout))
                    logger.LogWarning("Not every requeue reached the peers before stopping; anti-entropy repairs it when this computer is back");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not requeue the running jobs; start-up recovery requeues them next time");
        }
        GC.KeepAlive(hold);
    }
}

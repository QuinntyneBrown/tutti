using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;

namespace Tutti.Node.Scheduling;

/// <summary>
/// Hands back the runs of nodes that stopped heartbeating (L2-025). When enabled, every second the online member with the lowest
/// node ID checks for runs with no recent heartbeat or job announcement. A lone observer in a larger
/// factory waits for contact with another member. For an expired run it
/// writes <c>JobRequeued(lease-expired)</c>, which uses an attempt, or, on the last attempt,
/// <c>JobCompleted(Failed, "Lease expired - node &lt;name&gt; stopped responding")</c>. Only one member acts, so a lease
/// expires once factory-wide; the reducer applies only the first, should two members ever disagree about who is lowest.
/// </summary>
public sealed class LeaseMonitor(
    LedgerStore store,
    LocalLedger ledger,
    JobQueries queries,
    PeerTable peers,
    CurrentFactory factory,
    TimeProvider time,
    IConfiguration configuration,
    ILogger<LeaseMonitor> logger) : BackgroundService
{
    private readonly TimeSpan? _timeout = ReadTimeout(configuration, logger);

    private static TimeSpan? ReadTimeout(IConfiguration configuration, ILogger logger)
    {
        const string key = "Tutti:Lease:TimeoutSeconds";
        var value = configuration[key];
        if (value is null) return null;
        if (int.TryParse(value, out var seconds) && seconds >= 0)
            return seconds == 0 ? null : TimeSpan.FromSeconds(seconds);

        logger.LogWarning("Invalid {Setting}. Expected nonnegative whole seconds. Automatic lease expiry is disabled.", key);
        return null;
    }

    public static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(1);

    // A peer returning from isolation needs a heartbeat interval to catch up before it can
    // decide that other nodes are silent. Track continuity even while a lower ID is leading.
    private readonly Dictionary<Guid, DateTimeOffset> _connectedSince = new();
    private static readonly TimeSpan CatchUp = Worker.JobWorker.HeartbeatEvery;

    public const string Reason = "lease-expired";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_timeout is null) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await Task.Delay(CheckEvery, time, stoppingToken); }
            catch (OperationCanceledException) { break; }
            try { Check(); }
            catch (Exception ex) { logger.LogError(ex, "Lease check failed"); }
        }
    }

    /// <summary>Expires the leases this node is responsible for; public for tests.</summary>
    public void Check()
    {
        if (_timeout is not { } timeout) return;
        var known = peers.Snapshot();
        if (factory.Membership is null || known.Count == 0)
        {
            _connectedSince.Clear();
            return;
        }
        var me = ledger.NodeId;
        var now = time.GetUtcNow();
        var connected = known.Where(p => p.Status == PeerStatus.Online && !p.Unreachable && !p.ClockSkew
            && now - p.LastSeen < PeerTable.SuspectAfter).ToDictionary(p => p.NodeId, p => p.ContactSince);
        foreach (var lost in _connectedSince.Keys.Except(connected.Keys).ToArray()) _connectedSince.Remove(lost);
        foreach (var (id, contactSince) in connected)
        {
            // A leave or delivery failure followed by an announcement can fit between checks.
            if (!_connectedSince.TryGetValue(id, out var observed) || contactSince > observed)
                _connectedSince[id] = now;
        }

        // L2-025 AC3: only the online member with the lowest node ID writes the requeue.
        if (known.Any(p => p.Status == PeerStatus.Online && p.NodeId.CompareTo(me) < 0)) return;

        string? cursor = null;
        do
        {
            var page = queries.List(new JobQuery("running", Limit: JobQueries.MaxLimit, Cursor: cursor));
            foreach (var summary in page.Items)
            {
                if (store.GetJob(summary.JobId) is not { Status: JobStatus.Running, Node: { } node } job || node == me) continue;
                if (job.LastHeartbeatAt is not { } beat || now - beat <= timeout) continue;
                var runner = known.FirstOrDefault(p => p.NodeId == node);
                if (runner != null && runner.RunningJobs.Contains(job.JobId) && now - runner.LastSeen <= timeout) continue;

                // In a pair, the survivor must still be able to recover a sleeping worker.
                // Otherwise silence from everyone can mean this observer itself is isolated.
                if (known.Any(p => p.NodeId != node) &&
                    !_connectedSince.Any(pair => pair.Key != node && now - pair.Value >= CatchUp)) continue;
                // Incompatible peers retain the rejected packet time even after going offline.
                var announcementAge = runner?.ProtocolVersion == EnvelopeLayout.ProtocolVersion
                    ? now - runner.LastSeen : (TimeSpan?)null;
                Expire(job, node, runner, now - beat, announcementAge);
            }
            cursor = page.NextCursor;
        } while (cursor is not null);
    }

    private void Expire(JobState job, Guid node, Peer? runner, TimeSpan heartbeatAge, TimeSpan? announcementAge)
    {
        var lastAttempt = job.AttemptCount + 1 >= job.Draft.MaxAttempts;
        if (lastAttempt)
        {
            var name = runner?.Name;
            var who = string.IsNullOrWhiteSpace(name) ? $"computer {node.ToString()[..8]}" : name;
            ledger.Record(new JobCompleted
            {
                JobId = job.JobId, Node = node, Outcome = JobOutcome.Failed, Cause = FailureCauses.Interrupted, Summary = $"Lease expired - node {who} stopped responding",
            });
        }
        else ledger.Record(new JobRequeued { JobId = job.JobId, Node = node, Reason = Reason, ConsumesAttempt = true });
        logger.LogWarning("Job {JobId}: lease of {Node} expired; {Action} " +
            "heartbeatAgeMs={HeartbeatAgeMs} announcementAgeMs={AnnouncementAgeMs} listsJob={ListsJob}",
            job.JobId, node, lastAttempt ? "failed" : "requeued", (long)heartbeatAge.TotalMilliseconds,
            (long?)announcementAge?.TotalMilliseconds, announcementAge.HasValue ? runner?.RunningJobs.Contains(job.JobId) : null);
    }
}

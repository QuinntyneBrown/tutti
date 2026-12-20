namespace Tutti.Node.Scheduling;

/// <summary>
/// Spreads claims across the factory (L2-050 AC1). Without it, every free node sends an intent for the same new job at
/// once; one wins, and the others spend the 300 ms claim window on nothing, so a factory starts about one job per window.
/// Each queued job instead ranks the nodes that could take it by rendezvous hash of (job, node). The first node tries at
/// once, and each later one waits <see cref="Step"/> more, by which time it has seen the earlier node's intent and picks
/// another job. A node that cannot claim, because it is busy or paused, only costs the next one a step.
/// </summary>
public static class ClaimStagger
{
    public static readonly TimeSpan Step = TimeSpan.FromMilliseconds(50); // longer than an intent takes to reach the peers
    /// <summary>Half of <c>JobWorker.StaleIntent</c>, so the intent of a node that ranks first never looks stale to one that ranks last.</summary>
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>How many of <paramref name="rivals"/> rank before <paramref name="me"/> for the job.</summary>
    public static int Rank(Guid job, Guid me, IEnumerable<Guid> rivals)
    {
        var mine = Score(job, me);
        return rivals.Count(r => r != me && (Score(job, r) > mine || (Score(job, r) == mine && r.CompareTo(me) < 0)));
    }

    public static TimeSpan Delay(int rank) => TimeSpan.FromTicks(Math.Min(rank * Step.Ticks, MaxDelay.Ticks));

    /// <summary>A well-mixed 64-bit score of the pair; every node computes the same one.</summary>
    public static ulong Score(Guid job, Guid node)
    {
        Span<byte> a = stackalloc byte[16], b = stackalloc byte[16];
        job.TryWriteBytes(a);
        node.TryWriteBytes(b);
        var x = BitConverter.ToUInt64(a) ^ Mix(BitConverter.ToUInt64(b));
        var y = BitConverter.ToUInt64(a[8..]) ^ Mix(BitConverter.ToUInt64(b[8..]) + 0x9E3779B97F4A7C15UL);
        return Mix(x ^ Mix(y));
    }

    private static ulong Mix(ulong z) // splitmix64's finalizer
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

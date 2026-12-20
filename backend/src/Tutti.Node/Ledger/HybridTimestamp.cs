namespace Tutti.Node.Ledger;

/// <summary>
/// A hybrid-logical-clock timestamp packed in 64 bits: Unix milliseconds in the high 48 bits and a
/// logical counter in the low 16 (L2-011, L2-016).
/// </summary>
public static class HybridTimestamp
{
    public const int CounterBits = 16;

    public static long Pack(long unixMilliseconds, int counter) => (unixMilliseconds << CounterBits) | (uint)(counter & 0xFFFF);

    public static long Milliseconds(long timestamp) => timestamp >> CounterBits;

    public static DateTimeOffset ToDateTime(long timestamp) => DateTimeOffset.FromUnixTimeMilliseconds(Milliseconds(timestamp));
}

/// <summary>
/// A hybrid logical clock: issues strictly increasing timestamps from the injected clock (L2-057), and
/// merges the timestamps of accepted peer datagrams, so causal order holds across skewed clocks (L2-016 AC3).
/// </summary>
public sealed class LedgerClock(TimeProvider time)
{
    private readonly Lock _gate = new();
    private long _last;

    public long Now()
    {
        lock (_gate)
        {
            var physical = HybridTimestamp.Pack(time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
            _last = physical > _last ? physical : _last + 1;
            return _last;
        }
    }

    /// <summary>Merges a timestamp received from a peer (L2-016 AC3).</summary>
    public long Receive(long remote)
    {
        lock (_gate)
        {
            var physical = HybridTimestamp.Pack(time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
            _last = Math.Max(physical, Math.Max(_last, remote) + 1);
            return _last;
        }
    }

    /// <summary>Moves the clock past a timestamp already in the ledger, e.g. after a restart.</summary>
    public void Witness(long timestamp)
    {
        lock (_gate) if (timestamp > _last) _last = timestamp;
    }
}

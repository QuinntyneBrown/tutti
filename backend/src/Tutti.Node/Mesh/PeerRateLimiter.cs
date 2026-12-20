using System.Net;

namespace Tutti.Node.Mesh;

/// <summary>
/// A token bucket per source address and port: 200 datagrams a second, holding at most 200 (L2-046 AC2).
/// It runs before decryption, so it keys on the source, not on the untrusted sender ID inside.
/// </summary>
public sealed class PeerRateLimiter(TimeProvider time)
{
    public const int PerSecond = 200;
    public const int MaxSources = 4096;

    private readonly Lock _gate = new();
    private readonly Dictionary<IPEndPoint, Bucket> _buckets = [];

    public bool TryTake(IPEndPoint source)
    {
        var now = time.GetTimestamp();
        lock (_gate)
        {
            if (!_buckets.TryGetValue(source, out var bucket))
            {
                if (_buckets.Count >= MaxSources) EvictIdle();
                _buckets[source] = bucket = new Bucket { Tokens = PerSecond, Updated = now };
            }
            var elapsed = time.GetElapsedTime(bucket.Updated, now).TotalSeconds;
            bucket.Tokens = Math.Min(PerSecond, bucket.Tokens + elapsed * PerSecond);
            bucket.Updated = now;
            if (bucket.Tokens < 1) return false;
            bucket.Tokens -= 1;
            return true;
        }
    }

    // Spoofed source addresses must not grow the table without bound: forget the idlest half.
    private void EvictIdle()
    {
        foreach (var key in _buckets.OrderBy(b => b.Value.Updated).Take(MaxSources / 2).Select(b => b.Key).ToList())
            _buckets.Remove(key);
    }

    private sealed class Bucket
    {
        public double Tokens;
        public long Updated;
    }
}

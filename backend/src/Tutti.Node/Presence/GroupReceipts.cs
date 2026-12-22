using System.Buffers.Binary;
using Tutti.Node.Mesh;

namespace Tutti.Node.Presence;

/// <summary>Per-membership multicast receipts. A direct reply never counts as hearing the group (L2-008 AC5).</summary>
internal sealed class GroupReceipts(TimeProvider time)
{
    private readonly Dictionary<Guid, (DateTimeOffset Seen, DateTimeOffset Replied)> _recent = [];

    internal static uint Prefix(Guid id) => BinaryPrimitives.ReadUInt32BigEndian(id.ToByteArray(bigEndian: true));

    public bool ShouldReply(Guid peer, Announce announcement, Guid self)
    {
        lock (_recent)
        {
            var now = time.GetUtcNow();
            _recent.TryGetValue(peer, out var last);
            var reply = now - last.Replied >= TimeSpan.FromSeconds(1)
                && announcement.HeardPrefixes?.Contains(Prefix(self)) != true;
            _recent[peer] = (now, reply ? now : last.Replied);
            return reply;
        }
    }

    public uint[] Recent()
    {
        lock (_recent)
        {
            var cutoff = time.GetUtcNow() - TimeSpan.FromSeconds(5);
            foreach (var (peer, stamp) in _recent)
                if (stamp.Seen < cutoff) _recent.Remove(peer);
            return _recent.Keys.Take(64).Select(Prefix).ToArray();
        }
    }
}

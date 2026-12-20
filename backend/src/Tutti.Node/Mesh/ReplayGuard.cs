using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Mesh;

/// <summary>Accepts each sender's sequence number once and rejects skewed timestamps (L2-012).</summary>
public sealed class ReplayGuard(TimeProvider time)
{
    public const int WindowSize = 1024;
    public static readonly TimeSpan MaxSkew = TimeSpan.FromSeconds(120);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, SequenceWindow> _windows = [];
    private readonly HashSet<Guid> _skewed = [];

    /// <summary>Senders whose last authenticated datagram was rejected for clock skew.</summary>
    public IReadOnlyCollection<Guid> SkewedPeers
    {
        get { lock (_gate) return _skewed.ToList(); }
    }

    /// <summary>Returns null to accept, or <c>clock-skew</c> or <c>replay</c>. Call only for authenticated datagrams.</summary>
    public string? Check(Guid sender, ulong sequence, long timestamp)
    {
        var skew = Math.Abs(HybridTimestamp.Milliseconds(timestamp) - time.GetUtcNow().ToUnixTimeMilliseconds());
        lock (_gate)
        {
            if (skew > (long)MaxSkew.TotalMilliseconds)
            {
                _skewed.Add(sender);
                return RejectionReasons.ClockSkew;
            }

            if (!_windows.TryGetValue(sender, out var window)) _windows[sender] = window = new SequenceWindow();
            if (!window.TryAccept(sequence)) return RejectionReasons.Replay;
            _skewed.Remove(sender);
            return null;
        }
    }
}

/// <summary>The highest sequence number accepted and a ring of 1024 bits for the numbers up to it.</summary>
public sealed class SequenceWindow
{
    public const int WindowSize = 1024;
    private readonly ulong[] _seen = new ulong[WindowSize / 64];
    private ulong _highest;

    public bool TryAccept(ulong sequence)
    {
        if (sequence == 0) return false;
        if (sequence > _highest)
        {
            if (sequence - _highest >= WindowSize) Array.Clear(_seen);
            else for (var n = _highest + 1; n < sequence; n++) Clear(n);
            _highest = sequence;
            Set(sequence);
            return true;
        }
        if (_highest - sequence >= WindowSize || IsSet(sequence)) return false;
        Set(sequence);
        return true;
    }

    private bool IsSet(ulong n) => (_seen[(n % WindowSize) / 64] & (1UL << (int)(n % 64))) != 0;

    private void Set(ulong n) => _seen[(n % WindowSize) / 64] |= 1UL << (int)(n % 64);

    private void Clear(ulong n) => _seen[(n % WindowSize) / 64] &= ~(1UL << (int)(n % 64));
}

/// <summary>This node's envelope sequence numbers, reserved in persisted blocks (L2-012 AC2).</summary>
public sealed class SequenceCounter(NodeDatabase database)
{
    public const int BlockSize = 1000;

    private readonly Lock _gate = new();
    private ulong _next;
    private ulong _reservedThrough;

    public ulong Next()
    {
        lock (_gate)
        {
            if (_next == 0)
            {
                var stored = ReadReserved();
                _next = stored + 1;
                _reservedThrough = stored;
            }
            if (_next > _reservedThrough)
            {
                _reservedThrough += BlockSize;
                WriteReserved(_reservedThrough); // committed before any number in the block is used
            }
            return _next++;
        }
    }

    private ulong ReadReserved()
    {
        using var connection = database.Open();
        return Convert.ToUInt64(NodeDatabase.Scalar(connection, "SELECT COALESCE(MAX(reserved_through), 0) FROM mesh_sequence;"));
    }

    private void WriteReserved(ulong through)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO mesh_sequence (singleton, reserved_through) VALUES (1, $through)
            ON CONFLICT (singleton) DO UPDATE SET reserved_through = excluded.reserved_through;
            """;
        command.Parameters.AddWithValue("$through", (long)through);
        command.ExecuteNonQuery();
    }
}

/// <summary>Stamps and seals this node's outgoing messages.</summary>
public sealed class MeshSender(EnvelopeCodec codec, SequenceCounter sequences, LedgerClock clock, Guid factoryId, Guid nodeId, MeshMetrics? metrics = null)
{
    /// <summary>The factory ID of the key the codec seals with now; it changes when the secret rotates (L2-007).</summary>
    public Guid FactoryId => codec.SealFactoryId ?? factoryId;

    public Guid NodeId => nodeId;

    /// <summary>Seals one datagram to send; each counts towards <c>mesh_datagrams_sent_total</c> (L2-054).</summary>
    public byte[] Seal(MeshMessage message)
    {
        var datagram = codec.Seal(new EnvelopeHeader(FactoryId, nodeId, sequences.Next(), clock.Now()), message);
        metrics?.Sent();
        return datagram;
    }

    /// <summary>Seals under the key of another factory ID the codec holds, for <see cref="KeyRetired"/>.</summary>
    public byte[] SealUnder(Guid factoryIdOfKey, MeshMessage message)
    {
        var datagram = codec.SealUnder(new EnvelopeHeader(factoryIdOfKey, nodeId, sequences.Next(), clock.Now()), message);
        metrics?.Sent();
        return datagram;
    }
}

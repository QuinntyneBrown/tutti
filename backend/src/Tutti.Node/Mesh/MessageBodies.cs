using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace Tutti.Node.Mesh;

/// <summary>Thrown by <see cref="BodyReader"/> when a body ends early or a count runs past its end.</summary>
public sealed class MalformedBodyException(string message) : Exception(message);

/// <summary>
/// The binary body of each message type (L2-011). Integers are big-endian, GUIDs are in RFC 4122
/// byte order, strings are UTF-8 with a 16-bit length, and lists have a 16-bit count. Readers
/// ignore trailing bytes after the fields they know (L2-013).
/// </summary>
public static class MessageBodies
{
    public static byte[] Write(MeshMessage message)
    {
        var w = new BodyWriter();
        if (message is DirectedMessage directed) w.UInt64(directed.MessageId);
        switch (message)
        {
            case IssueReference issue:
                w.Guid(issue.JobId);
                w.UInt32(issue.Number);
                break;
            case PathCheck check:
                w.Guid(check.Id);
                w.Byte(check.Reply ? (byte)1 : (byte)0);
                break;
            case Announce a:
                w.String(a.NodeName);
                w.Byte(a.ProtocolVersion);
                w.Endpoint(a.Endpoint);
                w.UInt16(a.Capabilities.Count);
                foreach (var c in a.Capabilities) w.String(c);
                w.UInt16(a.TotalSlots);
                w.UInt16(a.FreeSlots);
                w.Byte(a.Accepting ? (byte)1 : (byte)0);
                w.UInt16(a.RunningJobs.Count);
                foreach (var j in a.RunningJobs) w.Guid(j);
                w.UInt16(a.Digest.Count);
                foreach (var d in a.Digest) { w.Guid(d.Origin); w.Int64(d.Sequence); }
                {
                    w.UInt16(0); // Reserved list count. Preserve the telemetry offset for existing peers.
                    var hasTelemetry = a.CpuPercent.HasValue || a.SentAtMs.HasValue || a.RttEchoes is { Count: > 0 };
                    if (a.HeardPrefixes is { Count: > 0 } || hasTelemetry)
                    {
                        var heard = a.HeardPrefixes ?? [];
                        w.UInt16(heard.Count);
                        foreach (var prefix in heard) w.UInt32(prefix);
                        if (hasTelemetry)
                        {
                            // L2-039 AC6: optional CPU percent (255 = unknown), sender clock ms and RTT echoes.
                            w.Byte(a.CpuPercent is { } c ? (byte)Math.Clamp(c, 0, 100) : (byte)255);
                            w.UInt32(a.SentAtMs ?? 0u);
                            var echoes = a.RttEchoes ?? [];
                            w.UInt16(echoes.Count);
                            foreach (var e in echoes)
                            {
                                w.UInt32(e.PeerPrefix);
                                w.UInt32(e.EchoSentAtMs);
                                w.UInt32(e.HoldMs);
                            }
                        }
                    }
                }
                break;
            case Leave:
                break;
            case Ack ack:
                w.UInt64(ack.AckedSequence);
                break;
            case EventsRequest e:
                w.Guid(e.Origin);
                w.Int64(e.FromSeq);
                w.Int64(e.ToSeq);
                break;
            case TransferChunk c:
                if (c.Sha256.Length != 32) throw new ArgumentException("SHA-256 must be 32 bytes.", nameof(message));
                w.Guid(c.TransferId);
                w.Byte((byte)c.Kind);
                w.UInt32((uint)c.TotalLength);
                w.UInt16(c.ChunkCount);
                w.Raw(c.Sha256);
                w.UInt16(c.Index);
                w.Bytes(c.Data);
                break;
            case Nack n:
                w.Guid(n.TransferId);
                w.Byte(n.Whole ? (byte)1 : (byte)0);
                w.UInt16(n.Missing.Count);
                foreach (var i in n.Missing) w.UInt16(i);
                break;
            case TransferComplete t:
                w.Guid(t.TransferId);
                break;
            case SecretRotation rotation:
                if (rotation.NewSecret.Length != 32) throw new ArgumentException("The secret must be 32 bytes.", nameof(message));
                w.Raw(rotation.NewSecret);
                w.Int64(rotation.Epoch);
                break;
            case KeyRetired:
                break;
            case LedgerEvents l:
                w.Bytes(l.Payload);
                break;
            case SubscribeOutput s:
                w.Guid(s.Subscription);
                w.Guid(s.JobId);
                w.Byte(s.Renew ? (byte)1 : (byte)0);
                break;
            case UnsubscribeOutput u:
                w.Guid(u.Subscription);
                break;
            default:
                throw new ArgumentException($"No body codec for {message.GetType().Name}.", nameof(message));
        }
        return w.ToArray();
    }

    // @remove-when tutti-peers drops nodes that emit the retired list between digest and optional telemetry.
    // Skip the retired list between the digest and optional telemetry on older peers.
    private static bool SkipLegacyList(ref BodyReader r)
    {
        if (r.Remaining == 0) return false;
        try
        {
            for (int i = 0, n = r.Count(2); i < n; i++) r.String();
            return true;
        }
        catch (MalformedBodyException) { return false; }
    }

    /// <summary>Reads a body; returns null for a type this node does not know.</summary>
    public static MeshMessage? Read(MeshMessageType type, ReadOnlySpan<byte> body)
    {
        var r = new BodyReader(body);
        switch (type)
        {
            case MeshMessageType.IssueReference:
                return new IssueReference(r.Guid(), r.UInt32());
            case MeshMessageType.PathCheck:
                return new PathCheck(r.Guid(), r.Byte() != 0);
            case MeshMessageType.Announce:
            {
                var name = r.String();
                var version = r.Byte();
                var endpoint = r.Endpoint();
                var capabilities = new List<string>();
                for (int i = 0, n = r.Count(2); i < n; i++) capabilities.Add(r.String());
                var total = r.UInt16();
                var free = r.UInt16();
                var accepting = r.Byte() != 0;
                var jobs = new List<Guid>();
                for (int i = 0, n = r.Count(16); i < n; i++) jobs.Add(r.Guid());
                var digest = new List<DigestEntry>();
                for (int i = 0, n = r.Count(24); i < n; i++) digest.Add(new DigestEntry(r.Guid(), r.Int64()));
                var extensions = SkipLegacyList(ref r);
                List<uint>? heard = null;
                int? cpuPercent = null;
                uint? sentAtMs = null;
                List<RttEcho>? rttEchoes = null;
                if (extensions && r.Remaining >= 2)
                {
                    var count = r.UInt16();
                    if (count <= 64 && r.Remaining >= count * 4)
                    {
                        heard = new(count);
                        for (int i = 0; i < count; i++) heard.Add(r.UInt32());
                        if (r.Remaining >= 7)
                        {
                            var rawCpu = r.Byte();
                            cpuPercent = rawCpu <= 100 ? rawCpu : null;
                            sentAtMs = r.UInt32();
                            var echoCount = r.UInt16();
                            if (echoCount <= 32 && r.Remaining >= echoCount * 12)
                            {
                                rttEchoes = new(echoCount);
                                for (int i = 0; i < echoCount; i++)
                                    rttEchoes.Add(new RttEcho(r.UInt32(), r.UInt32(), r.UInt32()));
                            }
                        }
                    }
                }
                return new Announce(name, version, endpoint, capabilities, total, free, accepting, jobs, digest, heard, cpuPercent, sentAtMs, rttEchoes);
            }
            case MeshMessageType.Leave:
                return new Leave();
            case MeshMessageType.Ack:
                return new Ack(r.UInt64());
            case MeshMessageType.TransferChunk:
                return new TransferChunk(r.Guid(), (TransferKind)r.Byte(), (int)Math.Min(r.UInt32(), int.MaxValue), r.UInt16(), r.Raw(32), r.UInt16(), r.Bytes());
            case MeshMessageType.Nack:
            {
                var id = r.UInt64();
                var transfer = r.Guid();
                var whole = r.Byte() != 0;
                var missing = new List<int>();
                for (int i = 0, n = r.Count(2); i < n; i++) missing.Add(r.UInt16());
                return new Nack(transfer, whole, missing) { MessageId = id };
            }
            case MeshMessageType.TransferComplete:
            {
                var id = r.UInt64();
                return new TransferComplete(r.Guid()) { MessageId = id };
            }
            case MeshMessageType.SecretRotation:
            {
                var id = r.UInt64();
                return new SecretRotation(r.Raw(32), r.Int64()) { MessageId = id };
            }
            case MeshMessageType.KeyRetired:
                return new KeyRetired();
            case MeshMessageType.LedgerEvents:
                return new LedgerEvents(r.Bytes());
            case MeshMessageType.SubscribeOutput:
            {
                var id = r.UInt64();
                return new SubscribeOutput(r.Guid(), r.Guid(), r.Byte() != 0) { MessageId = id };
            }
            case MeshMessageType.UnsubscribeOutput:
            {
                var id = r.UInt64();
                return new UnsubscribeOutput(r.Guid()) { MessageId = id };
            }
            case MeshMessageType.EventsRequest:
            {
                var id = r.UInt64();
                return new EventsRequest(r.Guid(), r.Int64(), r.Int64()) { MessageId = id };
            }
            default:
                return null;
        }
    }
}

public sealed class BodyWriter
{
    private readonly MemoryStream _stream = new();

    public void Byte(byte value) => _stream.WriteByte(value);

    public void UInt16(int value)
    {
        if (value is < 0 or > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(value), value, "Must fit in 16 bits.");
        Span<byte> b = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(b, (ushort)value);
        _stream.Write(b);
    }

    public void UInt64(ulong value)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(b, value);
        _stream.Write(b);
    }

    public void Int64(long value) => UInt64((ulong)value);

    public void UInt32(uint value)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(b, value);
        _stream.Write(b);
    }

    /// <summary>Fixed-size bytes, with no length prefix.</summary>
    public void Raw(ReadOnlySpan<byte> value) => _stream.Write(value);

    public void Guid(Guid value)
    {
        Span<byte> b = stackalloc byte[16];
        value.TryWriteBytes(b, bigEndian: true, out _);
        _stream.Write(b);
    }

    public void String(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        UInt16(bytes.Length);
        _stream.Write(bytes);
    }

    public void Bytes(ReadOnlySpan<byte> value)
    {
        UInt16(value.Length);
        _stream.Write(value);
    }

    public void Endpoint(IPEndPoint endpoint)
    {
        Bytes(endpoint.Address.GetAddressBytes());
        UInt16(endpoint.Port);
    }

    public byte[] ToArray() => _stream.ToArray();
}

public ref struct BodyReader(ReadOnlySpan<byte> body)
{
    private readonly ReadOnlySpan<byte> _body = body;
    private int _offset;

    public readonly int Remaining => _body.Length - _offset;

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > Remaining) throw new MalformedBodyException($"Needed {count} bytes at offset {_offset}, {Remaining} left.");
        var slice = _body.Slice(_offset, count);
        _offset += count;
        return slice;
    }

    public byte Byte() => Take(1)[0];

    public ushort UInt16() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    /// <summary>A list count whose items are at least <paramref name="itemSize"/> bytes each.</summary>
    public int Count(int itemSize)
    {
        var n = UInt16();
        if ((long)n * itemSize > Remaining) throw new MalformedBodyException($"A count of {n} runs past the end.");
        return n;
    }

    public ulong UInt64() => BinaryPrimitives.ReadUInt64BigEndian(Take(8));

    public long Int64() => (long)UInt64();

    public uint UInt32() => BinaryPrimitives.ReadUInt32BigEndian(Take(4));

    public byte[] Raw(int count) => Take(count).ToArray();

    public Guid Guid() => new(Take(16), bigEndian: true);

    public byte[] Bytes() => Take(UInt16()).ToArray();

    public string String()
    {
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(Take(UInt16())); }
        catch (DecoderFallbackException) { throw new MalformedBodyException("A string is not valid UTF-8."); }
    }

    public IPEndPoint Endpoint()
    {
        var address = Bytes();
        if (address.Length is not (4 or 16)) throw new MalformedBodyException($"An address of {address.Length} bytes.");
        var port = UInt16();
        return new IPEndPoint(new IPAddress(address), port);
    }
}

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
            default:
                throw new ArgumentException($"No body codec for {message.GetType().Name}.", nameof(message));
        }
        return w.ToArray();
    }

    /// <summary>Reads a body; returns null for a type this node does not know.</summary>
    public static MeshMessage? Read(MeshMessageType type, ReadOnlySpan<byte> body)
    {
        var r = new BodyReader(body);
        switch (type)
        {
            case MeshMessageType.Announce:
            {
                var name = r.String();
                var version = r.Byte();
                var endpoint = r.Endpoint();
                var capabilities = new List<string>();
                for (int i = 0, n = r.UInt16(); i < n; i++) capabilities.Add(r.String());
                var total = r.UInt16();
                var free = r.UInt16();
                var accepting = r.Byte() != 0;
                var jobs = new List<Guid>();
                for (int i = 0, n = r.Count(16); i < n; i++) jobs.Add(r.Guid());
                var digest = new List<DigestEntry>();
                for (int i = 0, n = r.Count(24); i < n; i++) digest.Add(new DigestEntry(r.Guid(), r.Int64()));
                return new Announce(name, version, endpoint, capabilities, total, free, accepting, jobs, digest);
            }
            case MeshMessageType.Leave:
                return new Leave();
            case MeshMessageType.Ack:
                return new Ack(r.UInt64());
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

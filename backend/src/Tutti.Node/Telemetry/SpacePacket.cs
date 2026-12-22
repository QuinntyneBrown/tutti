using System.Buffers.Binary;
using System.Text.Json;

namespace Tutti.Node.Telemetry;

public sealed record SpacePacket(int Apid, int Sequence, long UtcMs, Guid Node, JsonElement Body)
{
    static bool Supported(int id) => id is >= 1 and <= 22 or 100;

    public byte[] Encode()
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(Body);
        if (!Supported(Apid) || Sequence is < 0 or > 16383 || Node == Guid.Empty ||
            Body.ValueKind != JsonValueKind.Object || data.Length > 65476)
            throw new InvalidDataException("Invalid space packet");
        var bytes = new byte[31 + data.Length];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)((Apid == 100 ? 0x1800 : 0x0800) | Apid));
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)(0xc000 | Sequence));
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(4), (ushort)(bytes.Length - 7));
        bytes[6] = 1;
        BinaryPrimitives.WriteInt64BigEndian(bytes.AsSpan(7), UtcMs);
        Node.TryWriteBytes(bytes.AsSpan(15), true, out _);
        data.CopyTo(bytes, 31);
        return bytes;
    }

    public static SpacePacket? Decode(ReadOnlySpan<byte> bytes, int limit)
    {
        if (bytes.Length < 33 || bytes.Length > limit || bytes[6] != 1 ||
            BinaryPrimitives.ReadUInt16BigEndian(bytes[4..]) != bytes.Length - 7) return null;
        int header = BinaryPrimitives.ReadUInt16BigEndian(bytes);
        int id = header & 2047;
        int count = BinaryPrimitives.ReadUInt16BigEndian(bytes[2..]);
        var node = new Guid(bytes[15..31], true);
        if (!Supported(id) || header >> 11 != (id == 100 ? 3 : 1) || count < 0xc000 || node == Guid.Empty)
            return null;
        try
        {
            var body = JsonElement.Parse(bytes[31..], new JsonDocumentOptions { AllowDuplicateProperties = false });
            return body.ValueKind == JsonValueKind.Object
                ? new(id, count & 16383, BinaryPrimitives.ReadInt64BigEndian(bytes[7..]), node, body)
                : null;
        }
        catch (JsonException) { return null; }
    }
}

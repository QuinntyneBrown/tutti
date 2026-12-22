using System.Text.Json;
using Tutti.Station.Messages;

namespace Tutti.Node.Telemetry;

public sealed record SpacePacket(int Apid, int Sequence, long UtcMs, Guid Node, JsonElement Body)
{
    public byte[] Encode() => CcsdsCodec.SerializeEnvelope(Apid, Sequence, UtcMs, Node, Body, 65535);

    // Keep invalid datagrams out of the command slot without stopping the UDP loop.
    public static SpacePacket? Decode(ReadOnlySpan<byte> bytes, int limit)
    {
        if (bytes.Length > limit) return null;
        try
        {
            var packet = CcsdsCodec.DeserializeEnvelope(bytes, 65535);
            return new(packet.Apid, packet.Sequence, packet.UtcMs, packet.Node, packet.Body);
        }
        catch (InvalidDataException) { return null; }
    }
}

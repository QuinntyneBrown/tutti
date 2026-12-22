using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Tutti.Node.Storage;
using Tutti.Station.Messages;

namespace Tutti.Node.Telemetry;

public sealed class TelemetryOptions
{
    public Dictionary<string, OperatorGrant> Operators { get; set; } = new();
    public Dictionary<string, string> Networks { get; set; } = new();
    public int CommandTimeoutSeconds { get; set; } = 30;
    public string? Listen { get; set; }
    public string? Destination { get; set; }
    public int PathMtu { get; set; } = 1500;

    internal static TelemetryOptions Load(IConfiguration configuration)
    {
        var options = configuration.GetSection("Tutti:Telemetry").Get<TelemetryOptions>() ?? new();
        // Preserve existing one-way routes, including IPv6 and non-loopback destinations.
        if (options.Listen is null && options.Destination is null)
        {
            options.Listen = "127.0.0.1:47703";
            options.Destination = "127.0.0.1:47702";
        }
        if (IsOff(options.Listen)) options.Listen = null;
        if (IsOff(options.Destination)) options.Destination = null;
        return options;

        static bool IsOff(string? value) => string.IsNullOrWhiteSpace(value) ||
            value.Equals("off", StringComparison.OrdinalIgnoreCase);
    }
}

public interface ICommandReceiver
{
    void Receive(SpacePacket packet, IPEndPoint sender, TelemetryLink link, CancellationToken stopping);
}

public sealed class TelemetryLink(TelemetryOptions options, CurrentNode node,
    IEnumerable<ICommandReceiver> receivers) : BackgroundService
{
    readonly TaskCompletionSource<IPEndPoint> bound = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly int[] sequences = new int[23];
    UdpClient? socket;
    IPEndPoint? destination;
    public Task<IPEndPoint> Bound => bound.Task;

    long dropped, errors, sent;
    public long Dropped => Interlocked.Read(ref dropped);
    public long Errors => Interlocked.Read(ref errors);
    public long Sent => Interlocked.Read(ref sent);

    public bool Send(int apid, long utcMs, object body, IPEndPoint? target = null)
    {
        target ??= destination;
        if (socket == null || target == null || node.Identity == null) return false;
        int sequence = (Interlocked.Increment(ref sequences[apid]) - 1) & 16383;
        var source = node.Identity.NodeId;
        try
        {
            var data = body is CommandResponseMessage reply && apid == 22
                ? CcsdsCodec.Serialize(new CommandResponsePacket(sequence, utcMs, source, reply), options.PathMtu)
                : CcsdsCodec.SerializeEnvelope(apid, sequence, utcMs, source,
                    JsonSerializer.SerializeToElement(body, JsonSerializerOptions.Web), options.PathMtu);
            if (socket.Send(data, target) == data.Length)
            {
                Interlocked.Increment(ref sent);
                return true;
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidDataException)
        {
            if (e is SocketException) Interlocked.Increment(ref errors);
        }
        Interlocked.Increment(ref dropped);
        return false;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Listen == null && options.Destination == null) return;
        if (options.PathMtu is < 576 or > 65535) throw new ArgumentOutOfRangeException(nameof(options.PathMtu));
        destination = options.Destination == null ? null : IPEndPoint.Parse(options.Destination);
        var local = options.Listen == null
            ? new IPEndPoint(destination!.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0)
            : IPEndPoint.Parse(options.Listen);
        using var udp = new UdpClient(local);
        socket = udp;
        bound.SetResult((IPEndPoint)udp.Client.LocalEndPoint!);
        while (!stoppingToken.IsCancellationRequested)
        {
            UdpReceiveResult result;
            try { result = await udp.ReceiveAsync(stoppingToken); }
            catch (SocketException) { await Task.Delay(50, stoppingToken); continue; }
            if (options.Listen != null && SpacePacket.Decode(result.Buffer, options.PathMtu - 48) is { Apid: 100 } packet
                && packet.Node == node.Identity?.NodeId)
                foreach (var receiver in receivers) receiver.Receive(packet, result.RemoteEndPoint, this, stoppingToken);
        }
    }
}

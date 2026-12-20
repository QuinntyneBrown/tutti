using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Tutti.Node.Mesh;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>
/// The real <see cref="IMeshTransport"/> (L1-004, L2-010): one socket bound to the group port that joins the
/// group on each chosen interface, and one unicast socket that sends everything, so replies come back to it.
/// In isolated mode no socket is opened and sends do nothing.
/// </summary>
public sealed class UdpMeshTransport : IMeshTransport, IDisposable
{
    private const int SioUdpConnReset = -1744830452;
    private readonly Socket? _group;
    private readonly Socket? _unicast;
    private readonly IPEndPoint _groupEndpoint;
    private readonly IReadOnlyList<ChosenInterface> _interfaces;
    private readonly ILogger _logger;
    private readonly Channel<ReceivedDatagram> _inbox = Channel.CreateUnbounded<ReceivedDatagram>();
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _sendGate = new(1, 1);

    private UdpMeshTransport(MeshOptions options, IReadOnlyList<ChosenInterface> interfaces, ILogger logger, bool open)
    {
        _interfaces = interfaces;
        _logger = logger;
        _groupEndpoint = new IPEndPoint(IPAddress.Parse(options.Group), options.MulticastPort);
        LocalEndpoint = new IPEndPoint(interfaces.FirstOrDefault()?.Address ?? IPAddress.Loopback, options.UnicastPort);
        if (!open) return;

        _group = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        _group.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _group.Bind(new IPEndPoint(IPAddress.Any, options.MulticastPort));
        foreach (var nic in interfaces)
            _group.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(_groupEndpoint.Address, nic.Address));

        _unicast = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        _unicast.Bind(new IPEndPoint(IPAddress.Any, options.UnicastPort));
        _unicast.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
        _unicast.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true);
        if (OperatingSystem.IsWindows())
        {
            // An ICMP "port unreachable" from a vanished peer must not break the receive loop.
            _group.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
            _unicast.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
        }

        _ = ReceiveLoopAsync(_group);
        _ = ReceiveLoopAsync(_unicast);
    }

    public static UdpMeshTransport Open(MeshOptions options, InterfaceSelection selection, ILogger logger)
    {
        if (selection.Mode != MeshModes.Connected || selection.Interfaces.Count == 0)
            return new UdpMeshTransport(options, [], logger, open: false);
        RealWorldGuard.Check("a UDP socket");
        return new UdpMeshTransport(options, selection.Interfaces, logger, open: true);
    }

    public IPEndPoint LocalEndpoint { get; }

    public async ValueTask SendMulticastAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
    {
        if (_unicast is null) return;
        await _sendGate.WaitAsync(cancellationToken);
        try
        {
            foreach (var nic in _interfaces)
            {
                _unicast.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, nic.Address.GetAddressBytes());
                await SendAsync(datagram, _groupEndpoint, cancellationToken);
            }
        }
        finally
        {
            _sendGate.Release();
        }
    }

    public async ValueTask SendUnicastAsync(IPEndPoint to, ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
    {
        if (_unicast is null) return;
        await SendAsync(datagram, to, cancellationToken);
    }

    public async IAsyncEnumerable<ReceivedDatagram> ReceiveAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (await _inbox.Reader.WaitToReadAsync(cancellationToken))
            while (_inbox.Reader.TryRead(out var datagram))
                yield return datagram;
    }

    private async ValueTask SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint to, CancellationToken cancellationToken)
    {
        try
        {
            await _unicast!.SendToAsync(datagram, SocketFlags.None, to, cancellationToken);
        }
        catch (SocketException ex)
        {
            // UDP is best effort: a send that fails is a lost datagram, which the protocol already handles.
            _logger.LogDebug(ex, "Mesh send to {To} failed: {Error}", to, ex.SocketErrorCode);
        }
    }

    private async Task ReceiveLoopAsync(Socket socket)
    {
        var buffer = new byte[65_536];
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var result = await socket.ReceiveFromAsync(buffer, SocketFlags.None, any, _stop.Token);
                _inbox.Writer.TryWrite(new ReceivedDatagram((IPEndPoint)result.RemoteEndPoint, buffer.AsSpan(0, result.ReceivedBytes).ToArray()));
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                _logger.LogDebug(ex, "Mesh receive failed: {Error}", ex.SocketErrorCode);
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _group?.Dispose();
        _unicast?.Dispose();
        _inbox.Writer.TryComplete();
    }
}

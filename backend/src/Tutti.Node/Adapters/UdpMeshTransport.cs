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
    private readonly MeshOptions _options;
    private readonly IPEndPoint _groupEndpoint;
    private readonly ILogger _logger;
    private readonly Channel<ReceivedDatagram> _inbox = Channel.CreateUnbounded<ReceivedDatagram>();
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly Lock _gate = new();
    private Binding _binding;
    private bool _disposed;

    /// <summary>The sockets for one set of interfaces; replaced whole on <see cref="Rebind"/> (L2-044).</summary>
    private sealed class Binding(Socket? group, Socket? unicast, IReadOnlyList<ChosenInterface> interfaces, IPEndPoint local) : IDisposable
    {
        public Socket? Group { get; } = group;
        public Socket? Unicast { get; } = unicast;
        public IReadOnlyList<ChosenInterface> Interfaces { get; } = interfaces;
        public IPEndPoint Local { get; } = local;
        public CancellationTokenSource Stop { get; } = new();

        public void Dispose()
        {
            Stop.Cancel();
            Group?.Dispose();
            Unicast?.Dispose();
        }
    }

    private UdpMeshTransport(MeshOptions options, IReadOnlyList<ChosenInterface> interfaces, ILogger logger)
    {
        _options = options;
        _logger = logger;
        _groupEndpoint = new IPEndPoint(IPAddress.Parse(options.Group), options.MulticastPort);
        _binding = Bind(interfaces);
    }

    public static UdpMeshTransport Open(MeshOptions options, InterfaceSelection selection, ILogger logger)
    {
        var interfaces = selection.Mode == MeshModes.Connected ? selection.Interfaces : [];
        if (interfaces.Count > 0) RealWorldGuard.Check("a UDP socket");
        return new UdpMeshTransport(options, interfaces, logger);
    }

    /// <summary>Opens the sockets on <paramref name="interfaces"/>; none when there are none (isolated mode).</summary>
    private Binding Bind(IReadOnlyList<ChosenInterface> interfaces)
    {
        var local = new IPEndPoint(interfaces.FirstOrDefault()?.Address ?? IPAddress.Loopback, _options.UnicastPort);
        if (interfaces.Count == 0) return new Binding(null, null, [], local);

        var group = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        var unicast = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            group.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            group.Bind(new IPEndPoint(IPAddress.Any, _options.MulticastPort));
            foreach (var nic in interfaces)
                group.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(_groupEndpoint.Address, nic.Address));

            unicast.Bind(new IPEndPoint(IPAddress.Any, _options.UnicastPort));
            unicast.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
            unicast.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true);
            if (OperatingSystem.IsWindows())
            {
                // An ICMP "port unreachable" from a vanished peer must not break the receive loop.
                group.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
                unicast.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
            }
        }
        catch
        {
            group.Dispose();
            unicast.Dispose();
            throw;
        }

        var binding = new Binding(group, unicast, interfaces, local);
        _ = ReceiveLoopAsync(group, true, binding.Stop.Token);
        _ = ReceiveLoopAsync(unicast, false, binding.Stop.Token);
        return binding;
    }

    public IPEndPoint LocalEndpoint => Volatile.Read(ref _binding).Local;

    /// <summary>Closes the sockets and opens them on <paramref name="interfaces"/>, joining the group again (L2-044).</summary>
    public void Rebind(IReadOnlyList<ChosenInterface> interfaces)
    {
        if (interfaces.Count > 0) RealWorldGuard.Check("a UDP socket");
        _sendGate.Wait();
        try
        {
            lock (_gate)
            {
                if (_disposed) return;
                _binding.Dispose(); // the ports must be free before binding them again
                try
                {
                    // A cancelled receive may still hold the old port briefly on wake (L2-103).
                    // Keep unicast exclusive. Bound the time spent holding the send gate to 70 ms of waits.
                    for (int attempt = 0; ; attempt++)
                    {
                        try { _binding = Bind(interfaces); break; }
                        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse && attempt < 3)
                        {
                            Thread.Sleep(10 << attempt);
                        }
                    }
                }
                catch (SocketException ex)
                {
                    _logger.LogWarning(ex, "Could not open the mesh sockets again: {Error}; the node runs in isolated mode", ex.SocketErrorCode);
                    _binding = Bind([]);
                }
            }
        }
        finally
        {
            _sendGate.Release();
        }
    }

    public async ValueTask SendMulticastAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
    {
        await _sendGate.WaitAsync(cancellationToken);
        try
        {
            var binding = Volatile.Read(ref _binding);
            if (binding.Unicast is not { } unicast) return;
            foreach (var nic in binding.Interfaces)
            {
                unicast.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, nic.Address.GetAddressBytes());
                await SendAsync(unicast, datagram, _groupEndpoint, cancellationToken);
            }
        }
        catch (ObjectDisposedException) { } // rebound meanwhile: a lost datagram
        finally
        {
            _sendGate.Release();
        }
    }

    public async ValueTask SendUnicastAsync(IPEndPoint to, ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _binding).Unicast is not { } unicast) return;
        try { await SendAsync(unicast, datagram, to, cancellationToken); }
        catch (ObjectDisposedException) { } // rebound meanwhile: a lost datagram
    }

    public async IAsyncEnumerable<ReceivedDatagram> ReceiveAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (await _inbox.Reader.WaitToReadAsync(cancellationToken))
            while (_inbox.Reader.TryRead(out var datagram))
                yield return datagram;
    }

    private async ValueTask SendAsync(Socket socket, ReadOnlyMemory<byte> datagram, IPEndPoint to, CancellationToken cancellationToken)
    {
        try
        {
            await socket.SendToAsync(datagram, SocketFlags.None, to, cancellationToken);
        }
        catch (SocketException ex)
        {
            // UDP is best effort: a send that fails is a lost datagram, which the protocol already handles.
            _logger.LogDebug(ex, "Mesh send to {To} failed: {Error}", to, ex.SocketErrorCode);
        }
    }

    private async Task ReceiveLoopAsync(Socket socket, bool viaGroup, CancellationToken stop)
    {
        var buffer = new byte[65_536];
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var result = await socket.ReceiveFromAsync(buffer, SocketFlags.None, any, stop);
                _inbox.Writer.TryWrite(new ReceivedDatagram((IPEndPoint)result.RemoteEndPoint, buffer.AsSpan(0, result.ReceivedBytes).ToArray(), viaGroup));
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                if (stop.IsCancellationRequested) break;
                _logger.LogDebug(ex, "Mesh receive failed: {Error}", ex.SocketErrorCode);
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _binding.Dispose();
        }
        _inbox.Writer.TryComplete();
    }
}

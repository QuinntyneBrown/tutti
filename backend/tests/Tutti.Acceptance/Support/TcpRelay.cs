using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Tutti.Acceptance.Support;

/// <summary>
/// Passes TCP bytes to a port on this computer unchanged, so TLS goes through it, and can reset every open connection
/// at once, as a dropped Wi-Fi link would (L2-085, L2-086, L2-087: examples resume a stream after a drop).
/// </summary>
public sealed class TcpRelay : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly int _target;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<TcpClient, byte> _open = new();
    private int _accepted;

    public TcpRelay(int targetPort)
    {
        _target = targetPort;
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>The connections accepted so far.</summary>
    public int Accepted => Volatile.Read(ref _accepted);

    /// <summary>Resets every open connection now; returns how many there were.</summary>
    public int Cut()
    {
        var cut = 0;
        foreach (var client in _open.Keys)
        {
            if (!_open.TryRemove(client, out _)) continue;
            try
            {
                client.Client.LingerState = new LingerOption(true, 0);
                client.Dispose();
                cut++;
            }
            catch (Exception) { /* already gone */ }
        }
        return cut;
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (Exception) { return; }
            _open.TryAdd(client, 0);
            Interlocked.Increment(ref _accepted);
            _ = Task.Run(() => PipeAsync(client));
        }
    }

    private async Task PipeAsync(TcpClient client)
    {
        using (client)
        using (var server = new TcpClient())
        {
            try
            {
                await server.ConnectAsync(IPAddress.Loopback, _target, _stop.Token);
                var up = client.GetStream().CopyToAsync(server.GetStream(), _stop.Token);
                var down = server.GetStream().CopyToAsync(client.GetStream(), _stop.Token);
                await Task.WhenAny(up, down);
            }
            catch (Exception) { /* cut, or the other side closed */ }
            finally { _open.TryRemove(client, out _); }
        }
    }

    public ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        Cut();
        _stop.Dispose();
        return ValueTask.CompletedTask;
    }
}

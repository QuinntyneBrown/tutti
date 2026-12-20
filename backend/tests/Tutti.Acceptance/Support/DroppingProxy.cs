using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Tutti.Acceptance.Support;

/// <summary>
/// A TCP proxy in front of a node on a real port that loses answers: for the first <c>drop</c> connections it passes the
/// request on, waits for the node's first bytes of answer, then closes both sides without passing them back, so the
/// client sees its connection end after the node did the work (L2-079 AC4). Its address names localhost, and each request's
/// <c>Host</c> is rewritten to the node's, as the gateway does, since a node answers only its own.
/// </summary>
public sealed class DroppingProxy : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Uri _target;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<TcpClient, byte> _open = new();
    private int _toDrop;
    private int _dropped;
    private bool _down;

    public DroppingProxy(string target, int drop)
    {
        _target = new Uri(target);
        _toDrop = drop;
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    public string Address => $"http://localhost:{((IPEndPoint)_listener.LocalEndpoint).Port}";

    /// <summary>The answers lost so far.</summary>
    public int Dropped => Volatile.Read(ref _dropped);

    /// <summary>While true, every connection is reset at once, as when the Wi-Fi is off (L2-080 AC5).</summary>
    public bool Down
    {
        get => Volatile.Read(ref _down);
        set
        {
            Volatile.Write(ref _down, value);
            if (value) Cut(); // a kept-alive connection goes too
        }
    }

    /// <summary>Resets every open connection now, as a dropped link would (L2-083 AC2); returns how many there were.</summary>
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
            // Known before Down is read: Down's setter cuts it, or this sees Down, whichever runs second.
            _open.TryAdd(client, 0);
            if (Down)
            {
                _open.TryRemove(client, out _);
                client.Client.LingerState = new LingerOption(true, 0);
                client.Dispose();
                continue;
            }
            var drop = Interlocked.Decrement(ref _toDrop) >= 0;
            _ = Task.Run(() => PipeAsync(client, drop));
        }
    }

    private async Task PipeAsync(TcpClient client, bool drop)
    {
        using (client)
        using (var server = new TcpClient())
        {
            try
            {
                await server.ConnectAsync(_target.Host == "localhost" ? "127.0.0.1" : _target.Host, _target.Port, _stop.Token);
                var up = ForwardRequestsAsync(client.GetStream(), server.GetStream(), _target.Authority, _stop.Token);
                if (drop)
                {
                    var first = new byte[1];
                    await server.GetStream().ReadExactlyAsync(first, _stop.Token); // the node has answered
                    Interlocked.Increment(ref _dropped);
                    client.Client.LingerState = new LingerOption(true, 0); // a reset, as a dropped Wi-Fi link would give
                    return;
                }
                await Task.WhenAny(up, server.GetStream().CopyToAsync(client.GetStream(), _stop.Token));
            }
            catch (Exception) { /* either side went away */ }
            finally { _open.TryRemove(client, out _); }
        }
    }

    /// <summary>Passes each request on with its <c>Host</c> set to the node's, as the gateway does; bodies go by Content-Length.</summary>
    internal static async Task ForwardRequestsAsync(Stream from, Stream to, string authority, CancellationToken cancel)
    {
        var pending = new List<byte>();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            int end;
            while ((end = HeaderEnd(pending)) < 0)
            {
                var read = await from.ReadAsync(chunk, cancel);
                if (read == 0) return;
                pending.AddRange(chunk.AsSpan(0, read).ToArray());
            }
            var head = System.Text.Encoding.ASCII.GetString(pending.GetRange(0, end).ToArray());
            var lines = head.Split("\r\n").Select(l => l.StartsWith("Host:", StringComparison.OrdinalIgnoreCase) ? $"Host: {authority}" : l).ToList();
            var length = lines.Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && p[0].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                .Select(p => int.Parse(p[1].Trim())).FirstOrDefault();
            pending.RemoveRange(0, end + 4);
            while (pending.Count < length)
            {
                var read = await from.ReadAsync(chunk, cancel);
                if (read == 0) return;
                pending.AddRange(chunk.AsSpan(0, read).ToArray());
            }
            await to.WriteAsync(System.Text.Encoding.ASCII.GetBytes(string.Join("\r\n", lines) + "\r\n\r\n"), cancel);
            await to.WriteAsync(pending.GetRange(0, length).ToArray(), cancel);
            pending.RemoveRange(0, length);
        }
    }

    private static int HeaderEnd(List<byte> bytes)
    {
        for (var i = 0; i + 3 < bytes.Count; i++)
            if (bytes[i] == '\r' && bytes[i + 1] == '\n' && bytes[i + 2] == '\r' && bytes[i + 3] == '\n') return i;
        return -1;
    }

    public ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        _stop.Dispose();
        return ValueTask.CompletedTask;
    }
}

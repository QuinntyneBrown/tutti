using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace Tutti.Acceptance.Support;

/// <summary>
/// HTTPS in front of a node on a real port, as the gateway gives it (L2-082): TLS with a certificate from a
/// <see cref="TestAuthority"/>, then each request passed on with the node's <c>Host</c>.
/// </summary>
public sealed class TlsProxy : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly X509Certificate2 _certificate;
    private readonly Uri _target;
    private readonly CancellationTokenSource _stop = new();

    public TlsProxy(string target, X509Certificate2 certificate)
    {
        _target = new Uri(target);
        _certificate = certificate;
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    /// <summary>The proxy's address, named <paramref name="host"/> (it listens on 127.0.0.1).</summary>
    public string Address(string host = "localhost") => $"https://{host}:{((IPEndPoint)_listener.LocalEndpoint).Port}";

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (Exception) { return; }
            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        using (var server = new TcpClient())
        {
            try
            {
                await using var tls = new SslStream(client.GetStream());
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = _certificate }, _stop.Token);
                await server.ConnectAsync("127.0.0.1", _target.Port, _stop.Token);
                var up = DroppingProxy.ForwardRequestsAsync(tls, server.GetStream(), _target.Authority, _stop.Token);
                await Task.WhenAny(up, server.GetStream().CopyToAsync(tls, _stop.Token));
            }
            catch (Exception) { /* a refused handshake, or either side went away */ }
        }
    }

    public ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        _stop.Dispose();
        return ValueTask.CompletedTask;
    }
}

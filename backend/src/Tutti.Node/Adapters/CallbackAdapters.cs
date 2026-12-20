using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>The operating system's name lookup, for a callback's <c>.local</c> name (L2-073).</summary>
public sealed class SystemHostResolver : IHostResolver
{
    public async Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("DNS");
        try
        {
            return await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch (SocketException)
        {
            return [];
        }
    }
}

/// <summary>
/// Sends a callback over HTTP (L2-073). It connects to the checked address whatever the name resolves to now, so a
/// name cannot be pointed elsewhere between the check and the request; it follows no redirect and uses no proxy.
/// A test may post to this computer's loopback, where its own receiver listens; anything else is the outside world.
/// </summary>
public sealed class HttpCallbackTransport : ICallbackTransport
{
    public async Task<CallbackAnswer> PostAsync(CallbackPost post, CancellationToken cancellationToken)
    {
        if (!IPAddress.IsLoopback(post.Address)) RealWorldGuard.Check("callbacks to other computers");
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            ConnectTimeout = post.Timeout,
            ConnectCallback = async (context, token) =>
            {
                var socket = new Socket(post.Address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(post.Address, context.DnsEndPoint.Port), token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
        using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        using var request = new HttpRequestMessage(HttpMethod.Post, post.Url) { Content = new ByteArrayContent(post.Body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        request.Headers.UserAgent.ParseAdd("Tutti-Callback/1");
        foreach (var (name, value) in post.Headers) request.Headers.TryAddWithoutValidation(name, value);

        using var bound = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bound.CancelAfter(post.Timeout);
        var started = Stopwatch.GetTimestamp();
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, bound.Token);
            return new CallbackAnswer((int)response.StatusCode, null, Stopwatch.GetElapsedTime(started));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new CallbackAnswer(null, CallbackFailure.NoAnswer, Stopwatch.GetElapsedTime(started));
        }
        catch (HttpRequestException e) when (e.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused })
        {
            return new CallbackAnswer(null, CallbackFailure.Refused, Stopwatch.GetElapsedTime(started));
        }
        catch (HttpRequestException)
        {
            return new CallbackAnswer(null, CallbackFailure.Failed, Stopwatch.GetElapsedTime(started));
        }
    }
}

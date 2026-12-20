using System.Text.Json;
using Tutti.Node.Realtime;
using Tutti.Node.Security;

namespace Tutti.Node.Api;

public static class EventEndpoints
{
    public static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(20);

    // L2-033: Server-Sent Events that name the scopes that changed, never their content.
    public static RouteGroupBuilder MapEventEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/events", async (HttpContext context, LocalSession session, RealtimeHub hub, TimeProvider time) =>
        {
            if (!session.HasValidSession(context.Request))
            {
                await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "No session",
                    detail: "Reload the page to start a new session.").ExecuteAsync(context);
                return;
            }

            var response = context.Response;
            var ct = context.RequestAborted;
            StartStream(context);

            using var subscription = hub.Subscribe();
            await WriteAsync(response, "event: ready\ndata: {}\n\n", ct);
            try
            {
                Task<bool>? read = null;
                while (!ct.IsCancellationRequested)
                {
                    read ??= subscription.Reader.WaitToReadAsync(ct).AsTask();
                    using var tick = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var keepAlive = Task.Delay(KeepAliveInterval, time, tick.Token);
                    if (await Task.WhenAny(read, keepAlive) == keepAlive)
                    {
                        await WriteAsync(response, ": keepalive\n\n", ct);
                        continue;
                    }
                    await tick.CancelAsync();
                    if (!await read) break;
                    read = null;
                    while (subscription.Reader.TryRead(out var scopes))
                        await WriteAsync(response, $"event: data-changed\ndata: {JsonSerializer.Serialize(new { scopes })}\n\n", ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // The browser closed the stream.
            }
        });
        return api;
    }

    /// <summary>Sets the Server-Sent Events headers and turns off response buffering.</summary>
    public static void StartStream(HttpContext context)
    {
        var response = context.Response;
        response.Headers.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache, no-store";
        response.Headers["X-Accel-Buffering"] = "no";
        context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()?.DisableBuffering();
    }

    public static async Task WriteAsync(HttpResponse response, string text, CancellationToken ct)
    {
        await response.WriteAsync(text, ct);
        await response.Body.FlushAsync(ct);
    }
}

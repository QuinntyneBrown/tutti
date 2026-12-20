using System.Text.Json;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Worker;

namespace Tutti.Node.Api;

/// <summary>
/// <c>GET /api/jobs/{id}/output</c>. With <c>Accept: text/event-stream</c> it streams the job's output (L2-038 AC1):
/// <c>snapshot</c> with every recorded line, <c>output</c> with each batch of new lines while the run is active on
/// this node, then <c>end</c>. Otherwise it returns the texts as plain text. Output from peers comes with slice 063.
/// </summary>
public static class OutputEndpoint
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task HandleAsync(Guid id, HttpContext context, LedgerStore store, OutputLog output, LocalSession session, TimeProvider time)
    {
        if (store.GetJob(id) is null)
        {
            await JobEndpoints.JobNotFound(id).ExecuteAsync(context);
            return;
        }
        if (!context.Request.Headers.Accept.Any(a => a?.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase) == true))
        {
            await Results.Text(output.ReadText(id), "text/plain; charset=utf-8").ExecuteAsync(context);
            return;
        }
        if (!session.HasValidSession(context.Request))
        {
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "No session",
                detail: "Reload the page to start a new session.").ExecuteAsync(context);
            return;
        }

        var response = context.Response;
        var ct = context.RequestAborted;
        EventEndpoints.StartStream(context);
        using var subscription = output.Subscribe(id);
        try
        {
            await EventEndpoints.WriteAsync(response, Event("snapshot", subscription.Snapshot), ct);
            if (subscription.Live is { } live)
            {
                Task<bool>? read = null;
                while (!ct.IsCancellationRequested)
                {
                    read ??= live.WaitToReadAsync(ct).AsTask();
                    using var tick = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var keepAlive = Task.Delay(EventEndpoints.KeepAliveInterval, time, tick.Token);
                    if (await Task.WhenAny(read, keepAlive) == keepAlive)
                    {
                        await EventEndpoints.WriteAsync(response, ": keepalive\n\n", ct);
                        continue;
                    }
                    await tick.CancelAsync();
                    if (!await read) break; // the run ended
                    read = null;
                    var batch = new List<OutputLine>();
                    while (live.TryRead(out var line)) batch.Add(line);
                    if (batch.Count > 0) await EventEndpoints.WriteAsync(response, Event("output", batch), ct);
                }
            }
            await EventEndpoints.WriteAsync(response, "event: end\ndata: {}\n\n", ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The browser closed the stream.
        }
    }

    private static string Event(string name, IEnumerable<OutputLine> lines) =>
        $"event: {name}\ndata: {JsonSerializer.Serialize(new { lines = lines.Select(l => new { at = l.At, text = l.Text }) }, Json)}\n\n";
}

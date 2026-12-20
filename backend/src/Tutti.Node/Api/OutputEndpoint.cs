using System.Net;
using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Ledger;
using Tutti.Node.Output;
using Tutti.Node.Presence;
using Tutti.Node.Security;
using Tutti.Node.Worker;

namespace Tutti.Node.Api;

/// <summary>
/// <c>GET /api/jobs/{id}/output</c>. With <c>Accept: text/event-stream</c> it streams the job's output (L2-038 AC1):
/// <c>snapshot</c> with every recorded line, <c>output</c> with each batch of new lines while the run is active on
/// this node, then <c>end</c>. A job running on a peer is streamed from that peer, with the same events, through
/// <see cref="RemoteOutputClient"/> (slice 063). Otherwise it returns the texts recorded here as plain text. A client token
/// reads it for its own jobs only (L2-083); any other job is <c>404</c>.
/// </summary>
public static class OutputEndpoint
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task HandleAsync(Guid id, HttpContext context, LedgerStore store, OutputLog output, LocalSession session, TimeProvider time,
        PeerTable peers, RemoteOutputClient remote)
    {
        var job = store.GetJob(id);
        var client = context.Client();
        if (client is not null && job?.Client?.Id != client.Id) // L2-083 AC6: a client reads only its own jobs
        {
            await JobEndpoints.JobNotFound(id).ExecuteAsync(context);
            return;
        }
        var runner = output.IsActive(id) ? null : RunnerOf(id, job, peers);
        if (job is null && runner is null)
        {
            await JobEndpoints.JobNotFound(id).ExecuteAsync(context);
            return;
        }
        if (!context.Request.Headers.Accept.Any(a => a?.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase) == true))
        {
            await Results.Text(output.ReadText(id), "text/plain; charset=utf-8").ExecuteAsync(context);
            return;
        }
        if (client is null && !session.HasValidSession(context.Request))
        {
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "No session",
                detail: "Reload the page to start a new session.").ExecuteAsync(context);
            return;
        }

        var response = context.Response;
        var ct = context.RequestAborted;
        EventEndpoints.StartStream(context);
        if (runner is not null)
        {
            using var stream = await remote.OpenAsync(runner.NodeId, new IPEndPoint(IPAddress.Parse(runner.Address), runner.Port), id, ct);
            if (stream is not null)
            {
                await StreamRemoteAsync(response, stream, time, ct);
                return;
            }
            // The peer did not answer: what this node recorded, then the end.
        }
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

    /// <summary>The peer that runs the job: one whose announcement lists it, or the node the ledger says claimed it.</summary>
    internal static Peer? RunnerOf(Guid id, JobState? job, PeerTable peers)
    {
        var reachable = peers.Snapshot().Where(p => p.Status is PeerStatus.Online or PeerStatus.Suspect).ToList();
        return reachable.FirstOrDefault(p => p.RunningJobs.Contains(id))
            ?? (job is { Status: JobStatus.Running, Node: { } node } ? reachable.FirstOrDefault(p => p.NodeId == node) : null);
    }

    private static async Task StreamRemoteAsync(HttpResponse response, RemoteOutputStream stream, TimeProvider time, CancellationToken ct)
    {
        try
        {
            Task<bool>? read = null;
            while (!ct.IsCancellationRequested)
            {
                read ??= stream.Frames.WaitToReadAsync(ct).AsTask();
                using var tick = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var keepAlive = Task.Delay(EventEndpoints.KeepAliveInterval, time, tick.Token);
                if (await Task.WhenAny(read, keepAlive) == keepAlive)
                {
                    await EventEndpoints.WriteAsync(response, ": keepalive\n\n", ct);
                    continue;
                }
                await tick.CancelAsync();
                if (!await read) break; // the peer went away
                read = null;
                while (stream.Frames.TryRead(out var frame))
                {
                    if (frame.Event == "end")
                    {
                        await EventEndpoints.WriteAsync(response, "event: end\ndata: {}\n\n", ct);
                        return;
                    }
                    await EventEndpoints.WriteAsync(response, Event(frame.Event, frame.Lines), ct);
                }
            }
            await EventEndpoints.WriteAsync(response, "event: end\ndata: {}\n\n", ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The browser closed the stream; disposing it unsubscribes.
        }
    }

    private static string Event(string name, IEnumerable<OutputLine> lines) =>
        $"event: {name}\ndata: {JsonSerializer.Serialize(new { lines = lines.Select(l => new { at = l.At, text = l.Text }) }, Json)}\n\n";
}

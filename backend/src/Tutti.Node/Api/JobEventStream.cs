using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Ledger;
using Tutti.Node.Realtime;
using Tutti.Node.Scheduling;

namespace Tutti.Node.Api;

/// <summary>What a <c>status</c> event says about a job (L2-070); <see cref="Result"/> only on its final one.</summary>
public sealed record JobStatusEvent(Guid JobId, string Status, Guid? Node, string? Computer, int Attempt, JobWaiting? Waiting,
    JobResult? Result, string? Reason);

/// <summary>
/// One job's Server-Sent Events stream (L2-070): its current state at once, then a <c>status</c> event for each change
/// in its status, computer, attempt or <c>waiting</c>, local or replicated; the final one carries the result, then
/// <c>end</c>. Each event's id is <c>&lt;ledger time&gt;-&lt;output lines&gt;-&lt;waiting&gt;</c>, its place among the job's status
/// changes and output lines (L2-072). A <c>: keepalive</c> comment goes out after 20 s without events.
/// </summary>
public sealed class JobEventStream(LedgerStore store, RealtimeHub hub, TimeProvider time, UnrunnableJobs warnings,
    Settings.NodeSettingsStore settings, Presence.PeerTable peers, Storage.CurrentNode current)
{
    public static readonly TimeSpan KeepAliveInterval = EventEndpoints.KeepAliveInterval;

    private static readonly string[] Reasons =
        ["", JobWaiting.NoComputerAccepting, JobWaiting.KindNotAccepted, JobWaiting.MissingCapabilities, JobWaiting.NoAgent, JobWaiting.AllBusy];

    /// <summary>Streams job <paramref name="id"/> until it ends, the client leaves or <paramref name="ct"/> fires.</summary>
    public async Task RunAsync(HttpContext context, Guid id, CancellationToken ct)
    {
        var response = context.Response;
        EventEndpoints.StartStream(context);
        response.Headers.CacheControl = "no-store";

        using var subscription = hub.Subscribe();
        var scope = $"job:{id}";
        var position = new Position(0, 0, null, null);
        try
        {
            // L2-070 AC1: the job's current state at once.
            position = await SendCurrentAsync(response, id, position, ct);
            Task<bool>? read = null;
            while (!position.Ended && !ct.IsCancellationRequested)
            {
                read ??= subscription.Reader.WaitToReadAsync(ct).AsTask();
                using var tick = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var keepAlive = Task.Delay(KeepAliveInterval, time, tick.Token);
                if (await Task.WhenAny(read, keepAlive) == keepAlive)
                {
                    // A timer cancelled because the stream is closing is no keep-alive.
                    if (!keepAlive.IsCompletedSuccessfully) break;
                    await EventEndpoints.WriteAsync(response, ": keepalive\n\n", ct);
                    continue;
                }
                await tick.CancelAsync();
                if (!await read) break;
                read = null;
                var relevant = false;
                while (subscription.Reader.TryRead(out var scopes))
                    relevant |= scopes.Contains(scope) || scopes.Contains("peers") || scopes.Contains("node");
                if (relevant) position = await SendChangesAsync(response, id, position, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The client left, or its token was revoked (AC7).
        }
    }

    /// <summary>Where the stream is: the ledger time and output lines sent, and what the client last saw.</summary>
    private sealed record Position(long At, int Lines, string? Core, string? Full)
    {
        public bool Ended { get; init; }
    }

    private async Task<Position> SendCurrentAsync(HttpResponse response, Guid id, Position position, CancellationToken ct)
    {
        var job = store.GetJob(id)!;
        return await SendAsync(response, Current(job), Math.Max(position.At, LastAt(id)), position, ct);
    }

    /// <summary>Each change since the stream's place, in ledger order, then the current state when it differs.</summary>
    private async Task<Position> SendChangesAsync(HttpResponse response, Guid id, Position position, CancellationToken ct)
    {
        var events = store.EventsFor(id).DistinctBy(e => (e.Origin, e.Sequence)).Order(EventOrder.Instance).ToList();
        // Every change but the last is replayed from the events, so a quick Running between Queued and Succeeded is not lost.
        for (var i = 0; i < events.Count - 1; i++)
        {
            if (events[i].Timestamp <= position.At) continue;
            var state = JobReducer.Reduce(events.Take(i + 1), job => DependencyOutcome.Of(job.Draft.DependsOn, store.GetJob));
            if (state is null || state.Status.IsTerminal()) continue;
            var change = Describe(state, waiting: null);
            if (Core(change) != position.Core) position = await SendAsync(response, change, events[i].Timestamp, position, ct);
        }
        var current = store.GetJob(id);
        if (current is null) return position;
        var now = Current(current);
        var at = Math.Max(position.At, events.Count > 0 ? events[^1].Timestamp : 0);
        return Full(now) == position.Full ? position with { At = at } : await SendAsync(response, now, at, position, ct);
    }

    private JobStatusEvent Current(JobState job) => Describe(job, warnings.WaitingFor(job));

    private long LastAt(Guid id) => store.EventsFor(id).Select(e => e.Timestamp).DefaultIfEmpty(0).Max();

    private async Task<Position> SendAsync(HttpResponse response, JobStatusEvent change, long at, Position position, CancellationToken ct)
    {
        var next = new Position(at, position.Lines, Core(change), Full(change)) { Ended = change.Result is not null || IsTerminal(change) };
        var eventId = Id(next, change.Waiting);
        await EventEndpoints.WriteAsync(response,
            $"id: {eventId}\nevent: status\ndata: {JsonSerializer.Serialize(change, LedgerJson.Options)}\n\n", ct);
        if (next.Ended) await EventEndpoints.WriteAsync(response, $"id: {eventId}\nevent: end\ndata: {{}}\n\n", ct);
        return next;
    }

    private static bool IsTerminal(JobStatusEvent change) =>
        Enum.TryParse<JobStatus>(change.Status, out var status) && status.IsTerminal();

    /// <summary>The event id: ledger time, output lines sent, and which waiting reason the client last saw (L2-072).</summary>
    public static string Id(long at, int lines, string? waitingReason) => $"{at}-{lines}-{Array.IndexOf(Reasons, waitingReason ?? "")}";

    private static string Id(Position position, JobWaiting? waiting) => Id(position.At, position.Lines, waiting?.Reason);

    private static string Core(JobStatusEvent e) => $"{e.Status}|{e.Node}|{e.Attempt}";

    private static string Full(JobStatusEvent e) => $"{Core(e)}|{e.Waiting?.Reason}|{e.Waiting?.Message}|{e.Result is not null}";

    private JobStatusEvent Describe(JobState job, JobWaiting? waiting) => new(
        job.JobId,
        job.Status.ToString(),
        job.Node,
        ComputerName(job.Node),
        job.Status == JobStatus.Failed ? Math.Max(1, job.AttemptCount) : job.AttemptCount + 1,
        job.Status == JobStatus.Queued ? waiting : null,
        job.Status.IsTerminal() ? job.Result ?? new JobResult(null, null, null, null) : null,
        job.Reason);

    private string? ComputerName(Guid? node)
    {
        if (node is not { } id) return null;
        if (current.Identity?.NodeId == id) return settings.Current.Name;
        return peers.Snapshot().FirstOrDefault(p => p.NodeId == id)?.Name;
    }

    /// <summary>The request's address for the logs, with a token in it masked (L2-070 AC8).</summary>
    public static string LoggedAddress(HttpRequest request)
    {
        var query = request.Query.Count == 0 ? "" : "?" + string.Join("&", request.Query.SelectMany(q => q.Value.Select(v =>
            $"{Uri.EscapeDataString(q.Key)}={(string.Equals(q.Key, "access_token", StringComparison.OrdinalIgnoreCase) ? Security.Redactor.Mask : Uri.EscapeDataString(v ?? ""))}")));
        return $"{request.Path}{query}";
    }
}

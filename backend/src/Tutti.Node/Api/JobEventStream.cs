using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using Tutti.Node.Ledger;
using Tutti.Node.Output;
using Tutti.Node.Realtime;
using Tutti.Node.Scheduling;
using Tutti.Node.Worker;

namespace Tutti.Node.Api;

/// <summary>What a <c>status</c> event says about a job (L2-070); <see cref="Result"/> only on its final one.</summary>
public sealed record JobStatusEvent(Guid JobId, string Status, Guid? Node, string? Computer, int Attempt, JobWaiting? Waiting,
    JobResult? Result, string? Reason);

/// <summary>What an <c>output</c> event says: one line the agent wrote, redacted, and when (L2-071).</summary>
public sealed record JobOutputEvent(string Line, DateTimeOffset At);

/// <summary>
/// One job's Server-Sent Events stream (L2-070, L2-071): its current state at once, then a <c>status</c> event for each
/// change in its status, computer, attempt or <c>waiting</c>, local or replicated, and an <c>output</c> event for each
/// line its agent writes, on this computer or relayed from the peer that runs it. The final <c>status</c> event comes
/// after the last line and carries the result, then <c>end</c>. Each event's id is
/// <c>&lt;ledger time&gt;-&lt;output lines&gt;-&lt;waiting&gt;</c>, its place among the job's status changes and output lines
/// (L2-072). A <c>: keepalive</c> comment goes out after 20 s without events.
/// </summary>
public sealed class JobEventStream(LedgerStore store, RealtimeHub hub, TimeProvider time, UnrunnableJobs warnings,
    Settings.NodeSettingsStore settings, Presence.PeerTable peers, Storage.CurrentNode current, OutputLog output, RemoteOutputClient remote)
{
    public static readonly TimeSpan KeepAliveInterval = EventEndpoints.KeepAliveInterval;

    private LedgerStore Store => store;
    private RealtimeHub Hub => hub;
    private TimeProvider Time => time;

    /// <summary>How often the pump looks again for a run whose output has not started yet (real time).</summary>
    public static readonly TimeSpan OutputPoll = TimeSpan.FromMilliseconds(50);

    /// <summary>How long the final status waits for the last lines of a run to arrive (real time; a bound, not a protocol timer).</summary>
    public static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(3);

    private static readonly string[] Reasons =
        ["", JobWaiting.NoComputerAccepting, JobWaiting.KindNotAccepted, JobWaiting.MissingCapabilities, JobWaiting.NoAgent, JobWaiting.AllBusy];

    /// <summary>The event id: ledger time, output lines sent, and which waiting reason the client last saw (L2-072).</summary>
    public static string Id(long at, int lines, string? waitingReason) => $"{at}-{lines}-{Array.IndexOf(Reasons, waitingReason ?? "")}";

    /// <summary>Streams job <paramref name="id"/> until it ends, the client leaves or <paramref name="ct"/> fires.</summary>
    /// <param name="withOutput">False for <c>?include=status</c> (L2-071 AC3).</param>
    public async Task RunAsync(HttpContext context, Guid id, bool withOutput, CancellationToken ct)
    {
        EventEndpoints.StartStream(context);
        context.Response.Headers.CacheControl = "no-store";
        var session = new Session(this, context.Response, id, withOutput, ct);
        try
        {
            await session.RunAsync();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The client left, or its token was revoked (L2-070 AC7).
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>One open stream: where it is (ledger time, lines sent, what the client last saw) and its output pump.</summary>
    private sealed class Session(JobEventStream owner, HttpResponse response, Guid id, bool withOutput, CancellationToken ct) : IAsyncDisposable
    {
        private long _at;
        private int _lines;
        private string? _core;
        private string? _full;
        private bool _ended;
        private OutputPump? _pump;

        public async Task RunAsync()
        {
            using var subscription = owner.Hub.Subscribe();
            var scope = $"job:{id}";
            var job = owner.Store.GetJob(id)!;
            _at = owner.LastAt(id);
            if (job.Status.IsTerminal())
            {
                // A finished job: its lines, then its result and end.
                StartPump();
                await DrainAsync();
                await SendAsync(owner.Current(job), _at);
                return;
            }
            await SendAsync(owner.Current(job), _at);
            StartPump();

            Task<bool>? changed = null;
            Task<bool>? line = null;
            while (!_ended && !ct.IsCancellationRequested)
            {
                changed ??= subscription.Reader.WaitToReadAsync(ct).AsTask();
                if (_pump is not null) line ??= _pump.Lines.WaitToReadAsync(ct).AsTask();
                using var tick = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var keepAlive = Task.Delay(KeepAliveInterval, owner.Time, tick.Token);
                var waits = line is null ? new[] { changed, keepAlive } : [changed, line, keepAlive];
                var done = await Task.WhenAny(waits);
                if (done == keepAlive)
                {
                    // A timer cancelled because the stream is closing is no keep-alive.
                    if (!keepAlive.IsCompletedSuccessfully) break;
                    await WriteAsync(": keepalive\n\n");
                    continue;
                }
                await tick.CancelAsync();
                if (done == line)
                {
                    var more = await line;
                    line = null;
                    if (more) await SendLinesAsync();
                    else _pump = await StopPumpAsync(); // the run's output ended
                    continue;
                }
                if (!await changed) break;
                changed = null;
                var relevant = false;
                while (subscription.Reader.TryRead(out var scopes))
                    relevant |= scopes.Contains(scope) || scopes.Contains("peers") || scopes.Contains("node");
                if (relevant) await SendChangesAsync();
            }
        }

        /// <summary>Each change since the stream's place, in ledger order, then the current state when it differs.</summary>
        private async Task SendChangesAsync()
        {
            var events = owner.Store.EventsFor(id).DistinctBy(e => (e.Origin, e.Sequence)).Order(EventOrder.Instance).ToList();
            // Every change but the last is replayed from the events, so a quick Running between Queued and Succeeded is not lost.
            for (var i = 0; i < events.Count - 1; i++)
            {
                if (events[i].Timestamp <= _at) continue;
                var state = JobReducer.Reduce(events.Take(i + 1), job => DependencyOutcome.Of(job.Draft.DependsOn, owner.Store.GetJob));
                if (state is null || state.Status.IsTerminal()) continue;
                var change = owner.Describe(state, waiting: null);
                if (Core(change) != _core) await SendAsync(change, events[i].Timestamp);
            }
            if (owner.Store.GetJob(id) is not { } job) return;
            var now = owner.Current(job);
            var at = Math.Max(_at, events.Count > 0 ? events[^1].Timestamp : 0);
            // A new run, here or on a peer: follow its output.
            if (now.Status == nameof(JobStatus.Running) && _pump is null) StartPump();
            if (job.Status.IsTerminal()) await DrainAsync();
            if (Full(now) == _full) _at = at;
            else await SendAsync(now, at);
        }

        private void StartPump()
        {
            if (!withOutput || _pump is not null) return;
            _pump = owner.Pump(id, skip: _lines, ct);
        }

        private async Task<OutputPump?> StopPumpAsync()
        {
            if (_pump is not null) await _pump.DisposeAsync();
            return null;
        }

        /// <summary>The run's remaining lines, before the final status: waits for its output to end, up to <see cref="DrainTimeout"/>.</summary>
        private async Task DrainAsync()
        {
            if (_pump is null) return;
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(ct);
            bound.CancelAfter(DrainTimeout);
            try
            {
                while (await _pump.Lines.WaitToReadAsync(bound.Token)) await SendLinesAsync();
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // The run's output did not end in time; the result goes out anyway.
            }
            _pump = await StopPumpAsync();
        }

        private async Task SendLinesAsync()
        {
            while (_pump is not null && _pump.Lines.TryRead(out var line))
            {
                _lines++;
                var data = JsonSerializer.Serialize(new JobOutputEvent(line.Text, line.At), LedgerJson.Options);
                await WriteAsync($"id: {Id(_at, _lines, Waiting(_full))}\nevent: output\ndata: {data}\n\n");
            }
        }

        private async Task SendAsync(JobStatusEvent change, long at)
        {
            _at = at;
            _core = Core(change);
            _full = Full(change);
            var eventId = Id(_at, _lines, change.Waiting?.Reason);
            await WriteAsync($"id: {eventId}\nevent: status\ndata: {JsonSerializer.Serialize(change, LedgerJson.Options)}\n\n");
            if (change.Result is null) return;
            _ended = true;
            await WriteAsync($"id: {eventId}\nevent: end\ndata: {{}}\n\n");
        }

        private Task WriteAsync(string text) => EventEndpoints.WriteAsync(response, text, ct);

        private static string Core(JobStatusEvent e) => $"{e.Status}|{e.Node}|{e.Attempt}";

        private static string Full(JobStatusEvent e) => $"{Core(e)}|{e.Waiting?.Reason}|{e.Waiting?.Message}|{e.Result is not null}";

        /// <summary>The waiting reason inside a <see cref="Full"/> fingerprint, for the ids of output events.</summary>
        private static string? Waiting(string? full) => full?.Split('|') is { Length: > 3 } parts && parts[3].Length > 0 ? parts[3] : null;

        public async ValueTask DisposeAsync()
        {
            if (_pump is not null) await _pump.DisposeAsync();
        }
    }

    /// <summary>The lines of the job's output, from <paramref name="skip"/> on, as they are written.</summary>
    private sealed class OutputPump(Channel<OutputLine> lines, CancellationTokenSource stop, Task pumping) : IAsyncDisposable
    {
        public ChannelReader<OutputLine> Lines => lines.Reader;

        public async ValueTask DisposeAsync()
        {
            await stop.CancelAsync();
            try { await pumping; }
            catch (OperationCanceledException) { }
            stop.Dispose();
        }
    }

    /// <summary>
    /// Reads the job's output from where it is written: this computer's output log while the run is here, the peer that
    /// runs it (as <c>GET /api/jobs/{id}/output</c> does, L2-038), or else the lines recorded here.
    /// </summary>
    private OutputPump Pump(Guid id, int skip, CancellationToken ct)
    {
        var lines = Channel.CreateUnbounded<OutputLine>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
        var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var pumping = Task.Run(async () =>
        {
            var seen = 0;
            async ValueTask Emit(OutputLine line)
            {
                if (seen++ >= skip) await lines.Writer.WriteAsync(line, stop.Token);
            }
            try
            {
                while (true)
                {
                    var job = store.GetJob(id);
                    var runner = output.IsActive(id) ? null : OutputEndpoint.RunnerOf(id, job, peers);
                    if (runner is not null)
                    {
                        using var relayed = await remote.OpenAsync(runner.NodeId, new IPEndPoint(IPAddress.Parse(runner.Address), runner.Port), id, stop.Token);
                        if (relayed is not null)
                        {
                            await foreach (var frame in relayed.Frames.ReadAllAsync(stop.Token))
                            {
                                if (frame.Event == "end") return;
                                foreach (var line in frame.Lines) await Emit(line);
                            }
                            return;
                        }
                    }
                    // A run is under way but its output has not started here, or its peer has not answered yet: look again shortly.
                    if (!output.IsActive(id) && job is { Status: JobStatus.Running })
                    {
                        await Task.Delay(OutputPoll, stop.Token);
                        continue;
                    }
                    using var subscription = output.Subscribe(id);
                    foreach (var line in subscription.Snapshot) await Emit(line);
                    if (subscription.Live is { } live)
                        await foreach (var line in live.ReadAllAsync(stop.Token)) await Emit(line);
                    return;
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
            }
            finally
            {
                lines.Writer.TryComplete();
            }
        }, CancellationToken.None);
        return new OutputPump(lines, stop, pumping);
    }

    private JobStatusEvent Current(JobState job) => Describe(job, warnings.WaitingFor(job));

    private long LastAt(Guid id) => store.EventsFor(id).Select(e => e.Timestamp).DefaultIfEmpty(0).Max();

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

using System.Text;
using System.Text.Json.Nodes;

namespace Tutti.Cli.Commands;

/// <summary>
/// <c>tutti follow &lt;job ID&gt;</c>, and <c>tutti submit --follow</c> (L2-083): prints the job's output lines on standard
/// error as the agent prints them, read from <c>GET /api/jobs/{id}/output</c> as a stream, and its status changes as
/// <c>tutti wait</c> does; then ends as <c>tutti wait</c> does.
/// </summary>
public static class FollowCommand
{
    private static readonly HashSet<string> Options = ["--timeout", .. Connection.Global];

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "follow", Options, WaitCommand.RunFlags);
        if (a.Words.Count != 1 || !Guid.TryParse(a.Words[0], out var id))
            throw CliFailure.Usage(a.Has("--run") ? "Give one run ID: tutti follow --run <run ID>. tutti start prints it."
                : "Give one job ID: tutti follow <job ID>. tutti submit and tutti jobs print them.");
        var settings = WaitCommand.Read(a);
        var (api, _) = Connection.Open(a, context);
        using (api)
            return a.Has("--run") ? await RunWaiter.WaitAsync(api, id, settings, context, follow: true)
                : await FollowAsync(api, id, settings, context);
    }

    public static async Task<int> FollowAsync(TuttiApi api, Guid id, WaitCommand.Settings settings, CliContext context)
    {
        // Lines and status changes come from two loops: one writer, taken in turn.
        var shared = context with { Error = TextWriter.Synchronized(context.Error) };
        await using var lines = new OutputFollower(api, id, shared);
        return await WaitCommand.WaitAsync(api, id, settings, shared, lines);
    }
}

/// <summary>
/// Reads a job's output stream and prints each line once. Each connection starts with every line so far, so after a
/// drop it connects again and prints only the lines after the last one printed. A queued job's stream ends at once, so
/// it connects again until the job ends, then makes one last pass for the lines it has not printed.
/// </summary>
public sealed class OutputFollower : IAsyncDisposable
{
    /// <summary>Three keep-alives missed: the connection is gone even if nothing said so.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(60);

    /// <summary>How long the last pass may take once the job has ended.</summary>
    private static readonly TimeSpan Drain = TimeSpan.FromSeconds(10);

    private readonly TuttiApi _api;
    private readonly Guid _id;
    private readonly CliContext _context;
    private readonly CancellationTokenSource _stop;
    private readonly TaskCompletionSource _wake = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task _loop;
    private int _printed;
    private volatile bool _finishing;

    public OutputFollower(TuttiApi api, Guid id, CliContext context)
    {
        _api = api;
        _id = id;
        _context = context;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel);
        _loop = Task.Run(() => RunAsync(_stop.Token));
    }

    private async Task RunAsync(CancellationToken cancel)
    {
        var pause = _context.PollInterval ?? TimeSpan.FromSeconds(1);
        try
        {
            while (true)
            {
                var last = _finishing; // opened after the job ended, this connection carries every line
                try
                {
                    await ReadOnceAsync(cancel);
                }
                catch (Exception e) when (e is CliFailure or HttpRequestException or IOException or OperationCanceledException)
                {
                    // Dropped, or refused: the status reads say what matters, even when they stop the follower while this
                    // request was refused. Connect again, unless stopped.
                    if (cancel.IsCancellationRequested) return;
                }
                if (last) return;
                if (_finishing) continue;
                await Task.WhenAny(_wake.Task, Task.Delay(pause, cancel));
                cancel.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
    }

    private async Task ReadOnceAsync(CancellationToken cancel)
    {
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        silence.CancelAfter(Silence);
        using var response = await _api.StreamAsync($"/api/jobs/{_id}/output", silence.Token);
        await using var body = await response.Content.ReadAsStreamAsync(silence.Token);
        using var reader = new StreamReader(body, Encoding.UTF8);
        var seen = 0;
        string? name = null;
        var data = new StringBuilder();
        while (await reader.ReadLineAsync(silence.Token) is { } line)
        {
            silence.CancelAfter(Silence);
            if (line.Length == 0)
            {
                if (name is "snapshot" or "output") seen = await PrintAsync(data.ToString(), seen);
                else if (name == "end") return;
                name = null;
                data.Clear();
            }
            else if (line.StartsWith("event:", StringComparison.Ordinal)) name = line["event:".Length..].Trim();
            else if (line.StartsWith("data:", StringComparison.Ordinal)) data.Append(line["data:".Length..].TrimStart());
            // A line that starts with ':' is a keep-alive.
        }
    }

    private async Task<int> PrintAsync(string json, int seen)
    {
        if (json.Length == 0) return seen;
        foreach (var line in JsonNode.Parse(json)?["lines"] as JsonArray ?? [])
        {
            if (++seen <= _printed) continue; // printed before the connection dropped
            await _context.Error.WriteLineAsync(line?["text"]?.GetValue<string>() ?? "");
            _printed = seen;
        }
        return seen;
    }

    /// <summary>The job has ended: print the lines not printed yet, then stop.</summary>
    public async Task FinishAsync()
    {
        _finishing = true;
        _wake.TrySetResult();
        _stop.CancelAfter(Drain);
        await _loop;
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _loop;
        _stop.Dispose();
    }
}

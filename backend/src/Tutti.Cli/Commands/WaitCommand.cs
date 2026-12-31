using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tutti.Cli.Commands;

/// <summary>
/// <c>tutti wait &lt;job ID&gt;</c>, and the end of <c>tutti submit --wait</c> (L2-080): reads the job until it ends, then
/// prints its output on standard output, text as it is and JSON on one compact line (or indented with
/// <c>--pretty</c>). Status changes go to standard error unless <c>--quiet</c>. A lost connection is tried again until
/// Tutti answers; <c>--timeout</c> and Ctrl+C stop waiting without cancelling the job.
/// </summary>
public static class WaitCommand
{
    public const int Failed = 1;
    public const int Cancelled = 6;
    public const int TimedOut = 7;
    public const int Interrupted = 130;

    private static readonly HashSet<string> Options = ["--timeout", .. Connection.Global];
    public static readonly HashSet<string> Flags = ["--pretty", "--quiet"];

    /// <summary>What <c>wait</c> and <c>follow</c> take on their own: <c>--run</c> means the ID is a run's (L2-285).</summary>
    internal static readonly HashSet<string> RunFlags = ["--run", .. Flags];

    /// <summary>How <c>wait</c> behaves: output style, quiet, and how long to wait at most.</summary>
    public sealed record Settings(bool Pretty, bool Quiet, TimeSpan? Timeout, string? TimeoutText);

    public static Settings Read(Arguments a)
    {
        TimeSpan? timeout = null;
        if (a["--timeout"] is { } text)
            timeout = TimeSpan.FromSeconds(Durations.ToSeconds(text)
                ?? throw CliFailure.Usage("--timeout is a number of seconds, or a duration such as 30s, 10m or 2h."));
        return new Settings(a.Has("--pretty"), a.Has("--quiet"), timeout, a["--timeout"]);
    }

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "wait", Options, WaitCommand.RunFlags);
        if (a.Words.Count != 1 || !Guid.TryParse(a.Words[0], out var id))
            throw CliFailure.Usage(a.Has("--run") ? "Give one run ID: tutti wait --run <run ID>. tutti start prints it."
                : "Give one job ID: tutti wait <job ID>. tutti submit and tutti jobs print them.");
        var settings = Read(a);
        var (api, _) = Connection.Open(a, context);
        using (api)
            return a.Has("--run") ? await RunWaiter.WaitAsync(api, id, settings, context, follow: false)
                : await WaitAsync(api, id, settings, context);
    }

    public static async Task<int> WaitAsync(TuttiApi api, Guid id, Settings settings, CliContext context, OutputFollower? follower = null)
    {
        var verb = follower is null ? "waiting" : "following";
        using var deadline = settings.Timeout is { } t ? new CancellationTokenSource(t) : new CancellationTokenSource();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel, deadline.Token);
        var first = context.PollInterval ?? TimeSpan.FromSeconds(1);
        var most = first * 5;
        var delay = first;
        string? shown = null, waitingShown = null;
        var lost = false;
        try
        {
            while (true)
            {
                JsonNode job;
                try
                {
                    (job, _) = await api.SendAsync(HttpMethod.Get, $"/api/jobs/{id}", cancel: stop.Token);
                }
                catch (CliFailure failure) when (failure.Status == HttpStatusCode.NotFound)
                {
                    throw new CliFailure(ExitCodes.Refused, $"No job {id} for this token");
                }
                catch (CliFailure failure) when (failure.ExitCode == ExitCodes.Unreachable)
                {
                    if (!lost && !settings.Quiet) await context.Error.WriteLineAsync("Lost touch with Tutti. Trying again…");
                    lost = true;
                    await Task.Delay(most, stop.Token);
                    continue;
                }
                lost = false;

                var status = job["status"]?.GetValue<string>() ?? "";
                var lifecycle = job["lifecycle"]?.GetValue<string>();
                var line = status switch
                {
                    "Running" => job["nodeName"]?.GetValue<string>() is { Length: > 0 } computer ? $"{lifecycle ?? status} on {computer}" : lifecycle ?? status,
                    "Blocked" when lifecycle is null => "Blocked until the jobs it depends on finish",
                    "Failed" or "Cancelled" => null, // said below, with the reason
                    _ => lifecycle ?? status,
                };
                if (line is not null && line != shown && !settings.Quiet) await context.Error.WriteLineAsync(line);
                shown = line ?? shown;
                var waiting = job["waiting"]?["message"]?.GetValue<string>();
                if (waiting is { Length: > 0 } && waiting != waitingShown && !settings.Quiet) await context.Error.WriteLineAsync(waiting);
                waitingShown = waiting;

                if (status is "Succeeded" or "Failed" or "Cancelled")
                {
                    if (follower is not null) await follower.FinishAsync(); // the lines not printed yet come first
                    return await EndAsync(job, status, settings, context);
                }
                await Task.Delay(delay, stop.Token);
                delay = delay + first > most ? most : delay + first;
            }
        }
        catch (OperationCanceledException) when (context.Cancel.IsCancellationRequested)
        {
            await context.Error.WriteLineAsync($"Stopped {verb}. The job keeps running; cancel it with: tutti cancel {id}");
            return Interrupted;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            var still = shown?.StartsWith("Working", StringComparison.Ordinal) == true ? "working" :
                shown is { } s && s.StartsWith("Running", StringComparison.Ordinal) ? "running" : (shown ?? "waiting").ToLowerInvariant();
            await context.Error.WriteLineAsync(follower is null
                ? $"Stopped waiting after {settings.TimeoutText}. The job is still {still}; tutti wait {id} waits again."
                : $"Stopped following after {settings.TimeoutText}. The job is still {still}; tutti follow {id} follows it again.");
            return TimedOut;
        }
    }

    private static async Task<int> EndAsync(JsonNode job, string status, Settings settings, CliContext context)
    {
        var result = job["result"];
        if (result?["output"] is { } output) await WriteOutputAsync(output, IsJson(job), settings.Pretty, context);
        switch (status)
        {
            case "Succeeded":
                return ExitCodes.Ok;
            case "Failed":
                await context.Error.WriteLineAsync($"The job failed: {result?["summary"]?.GetValue<string>() ?? "no summary"}");
                foreach (var error in result?["outputErrors"] as JsonArray ?? [])
                    await context.Error.WriteLineAsync($"{error?["path"]?.GetValue<string>()}: {error?["message"]?.GetValue<string>()}");
                return Failed;
            default:
                var who = job["cancelledBy"]?["name"]?.GetValue<string>() ?? "the owner, in the Tutti app";
                await context.Error.WriteLineAsync($"The job was cancelled by {who}");
                return Cancelled;
        }
    }

    private static bool IsJson(JsonNode job) =>
        string.Equals(job["draft"]?["output"]?["format"]?.GetValue<string>(), "json", StringComparison.OrdinalIgnoreCase);

    /// <summary>Text as it is, ending with a line break; JSON compact on one line, or indented.</summary>
    public static async Task WriteOutputAsync(JsonNode output, bool json, bool pretty, CliContext context)
    {
        string text;
        if (!json && output is JsonValue value && value.TryGetValue<string>(out var plain)) text = plain;
        else text = output.ToJsonString(new JsonSerializerOptions { WriteIndented = pretty, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        if (pretty) text = text.Replace("\r\n", "\n");
        await context.Out.WriteAsync(text.EndsWith('\n') ? text : text + "\n");
    }
}

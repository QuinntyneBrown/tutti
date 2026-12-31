using System.Net;
using System.Text.Json.Nodes;

namespace Tutti.Cli.Commands;

/// <summary><c>tutti workflows</c> (L2-285): the saved workflows this token may start, with their parameters.</summary>
public static class WorkflowsCommand
{
    private static readonly HashSet<string> Options = [.. Connection.Global];

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "workflows", Options);
        if (a.Words.Count > 0) throw CliFailure.Usage("tutti workflows takes no words.");
        var (api, _) = Connection.Open(a, context);
        using (api)
        {
            var (body, _) = await api.SendAsync(HttpMethod.Get, "/api/client/workflows");
            var rows = ((JsonArray)body).Select(w => (Id: w!["id"]!.GetValue<string>(), Title: w["title"]!.GetValue<string>(),
                Parameters: string.Join(' ', w["parameters"]!.AsArray().Select(p => p!["required"]!.GetValue<bool>() ? $"{p["name"]}" : $"[{p["name"]}]")))).ToList();
            if (rows.Count == 0)
            {
                await context.Error.WriteLineAsync("No workflows. The owner chooses them for this token in Tutti, under Clients & network.");
                return ExitCodes.Ok;
            }
            var title = Math.Max("TITLE".Length, rows.Max(r => r.Title.Length));
            await context.Out.WriteLineAsync($"{"ID",-36}  {"TITLE".PadRight(title)}  PARAMETERS");
            foreach (var r in rows) await context.Out.WriteLineAsync($"{r.Id,-36}  {r.Title.PadRight(title)}  {r.Parameters}".TrimEnd());
        }
        return ExitCodes.Ok;
    }
}

/// <summary>
/// <c>tutti start &lt;workflow&gt;</c> (L2-285): starts a saved workflow by its ID or title with <c>--param name=value</c>, and prints
/// the run's ID. <c>--wait</c> and <c>--follow</c> then wait for it.
/// </summary>
public static class StartCommand
{
    private static readonly HashSet<string> Options = ["--param", "--tier", "--key", "--callback", "--timeout", .. Connection.Global];
    private static readonly HashSet<string> Flags = ["--wait", "--follow", .. WaitCommand.Flags];

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "start", Options, Flags);
        if (a.Words.Count == 0) throw CliFailure.Usage("Give a workflow's ID or title: tutti start <workflow>. tutti workflows lists them.");
        var follow = a.Has("--follow");
        if (follow && a.Has("--wait")) throw CliFailure.Usage("Use --wait or --follow, not both: --follow waits too.");
        var wait = a.Has("--wait") || follow ? WaitCommand.Read(a) : null;
        if (wait is null && (a.Has("--pretty") || a.Has("--quiet") || a["--timeout"] is not null))
            throw CliFailure.Usage("--pretty, --quiet and --timeout go with --wait or --follow.");

        var parameters = new JsonObject();
        foreach (var given in a.All("--param"))
        {
            if (given.Split('=', 2) is not [{ Length: > 0 } name, var value]) throw CliFailure.Usage("--param is name=value.");
            if (!parameters.TryAdd(name, value)) throw CliFailure.Usage($"--param {name} is given twice.");
        }
        var body = new JsonObject { ["parameters"] = parameters };
        if (SubmitCommand.Tier(a) is { } tier) body["modelTier"] = tier;
        if (SubmitCommand.Callback(a, context) is { } callback) body["callback"] = callback;

        var key = a["--key"] ?? $"tutti-{Guid.NewGuid():N}";
        var (api, _) = Connection.Open(a, context);
        using (api)
        {
            var workflow = await FindAsync(api, string.Join(' ', a.Words));
            JsonNode answer;
            try { (answer, _) = await api.SendAsync(HttpMethod.Post, $"/api/client/workflows/{workflow}/runs", body, new Dictionary<string, string> { ["Idempotency-Key"] = key }); }
            catch (CliFailure e) when (e.Status == HttpStatusCode.NotFound) { throw None(workflow.ToString()); }
            var run = answer["runId"]!.GetValue<Guid>();
            if (wait is null)
            {
                await context.Out.WriteLineAsync(run.ToString());
                return ExitCodes.Ok;
            }
            await context.Error.WriteLineAsync($"Run {run}");
            return await RunWaiter.WaitAsync(api, run, wait, context, follow);
        }
    }

    private static async Task<Guid> FindAsync(TuttiApi api, string wanted)
    {
        if (Guid.TryParse(wanted, out var id)) return id;
        var (list, _) = await api.SendAsync(HttpMethod.Get, "/api/client/workflows");
        var found = ((JsonArray)list).Where(w => string.Equals(w!["title"]!.GetValue<string>(), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        return found.Count switch
        {
            1 => found[0]!["id"]!.GetValue<Guid>(),
            0 => throw None(wanted),
            _ => throw CliFailure.Usage($"{found.Count} workflows are called {wanted}. Use the ID; tutti workflows lists them."),
        };
    }

    private static CliFailure None(string wanted) =>
        new(ExitCodes.Refused, $"This token can start no workflow {wanted}. The owner chooses them in Tutti, under Clients & network.");
}

/// <summary>
/// Waits for a workflow run (L2-285), as <see cref="WaitCommand"/> does for a job: status changes on standard error, the finished
/// run as JSON on standard output, and the same exit codes. Following adds a line for each step that changes.
/// </summary>
public static class RunWaiter
{
    public static async Task<int> WaitAsync(TuttiApi api, Guid id, WaitCommand.Settings settings, CliContext context, bool follow)
    {
        using var deadline = settings.Timeout is { } t ? new CancellationTokenSource(t) : new CancellationTokenSource();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel, deadline.Token);
        var first = context.PollInterval ?? TimeSpan.FromSeconds(1);
        var (delay, most) = (first, first * 5);
        var steps = new Dictionary<int, string>();
        string? shown = null;
        var lost = false;
        try
        {
            while (true)
            {
                JsonNode run;
                try { (run, _) = await api.SendAsync(HttpMethod.Get, $"/api/client/runs/{id}", cancel: stop.Token); }
                catch (CliFailure e) when (e.Status == HttpStatusCode.NotFound) { throw new CliFailure(ExitCodes.Refused, $"No run {id} for this token"); }
                catch (CliFailure e) when (e.ExitCode == ExitCodes.Unreachable)
                {
                    if (!lost && !settings.Quiet) await context.Error.WriteLineAsync("Lost touch with Tutti. Trying again…");
                    lost = true;
                    await Task.Delay(most, stop.Token);
                    continue;
                }
                lost = false;

                foreach (var step in follow && !settings.Quiet ? run["steps"]!.AsArray() : [])
                {
                    var (number, state) = (step!["step"]!.GetValue<int>(), (step["lifecycle"] ?? step["status"])!.GetValue<string>());
                    if (steps.GetValueOrDefault(number) == state) continue;
                    steps[number] = state;
                    await context.Error.WriteLineAsync($"{number}. {step["title"]}: {state}");
                }
                var status = run["status"]!.GetValue<string>();
                var lifecycle = run["lifecycle"]?.GetValue<string>() ?? status;
                if (lifecycle != shown && !settings.Quiet) await context.Error.WriteLineAsync(lifecycle);
                shown = lifecycle;
                if (run["finished"]!.GetValue<bool>())
                {
                    await WaitCommand.WriteOutputAsync(run, json: true, settings.Pretty, context);
                    return status switch { "Failed" => WaitCommand.Failed, "Cancelled" => WaitCommand.Cancelled, _ => ExitCodes.Ok };
                }
                await Task.Delay(delay, stop.Token);
                delay = delay + first > most ? most : delay + first;
            }
        }
        catch (OperationCanceledException) when (context.Cancel.IsCancellationRequested)
        {
            await context.Error.WriteLineAsync($"Stopped waiting. The run goes on; tutti wait --run {id} waits again.");
            return WaitCommand.Interrupted;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            await context.Error.WriteLineAsync($"Stopped waiting after {settings.TimeoutText}. The run goes on; tutti wait --run {id} waits again.");
            return WaitCommand.TimedOut;
        }
    }
}

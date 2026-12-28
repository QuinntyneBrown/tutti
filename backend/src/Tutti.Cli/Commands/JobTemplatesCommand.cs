using System.Net;
using System.Text.Json.Nodes;

namespace Tutti.Cli.Commands;

/// <summary><c>tutti job-templates</c> (L2-317): the saved job templates this token may start, with their parameters.</summary>
public static class JobTemplatesCommand
{
    private static readonly HashSet<string> Options = [.. Connection.Global];

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "job-templates", Options);
        if (a.Words.Count > 0) throw CliFailure.Usage("tutti job-templates takes no words.");
        var (api, _) = Connection.Open(a, context);
        using (api)
        {
            var (body, _) = await api.SendAsync(HttpMethod.Get, "/api/client/job-templates");
            var rows = ((JsonArray)body).Select(t => (Id: t!["id"]!.GetValue<string>(), Title: t["title"]!.GetValue<string>(),
                Parameters: string.Join(' ', t["parameters"]!.AsArray().Select(p => p!["required"]!.GetValue<bool>() ? $"{p["name"]}" : $"[{p["name"]}]")))).ToList();
            if (rows.Count == 0)
            {
                await context.Error.WriteLineAsync("No job templates. The owner chooses them for this token in Tutti, under Clients & network.");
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
/// <c>tutti run &lt;job-template&gt;</c> (L2-317): starts a saved job template by its ID or title with <c>--param name=value</c>,
/// printing the job's ID. <c>--wait</c> and <c>--follow</c> delegate to <see cref="WaitCommand"/> / <see cref="FollowCommand"/>.
/// </summary>
public static class RunCommand
{
    private static readonly HashSet<string> Options = ["--param", "--tier", "--key", "--callback", "--timeout", .. Connection.Global];
    private static readonly HashSet<string> Flags = ["--wait", "--follow", .. WaitCommand.Flags];

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "run", Options, Flags);
        if (a.Words.Count == 0) throw CliFailure.Usage("Give a job template's ID or title: tutti run <job-template>. tutti job-templates lists them.");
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
            var template = await FindAsync(api, string.Join(' ', a.Words));
            JsonNode answer;
            try { (answer, _) = await api.SendAsync(HttpMethod.Post, $"/api/client/job-templates/{template}/jobs", body, new Dictionary<string, string> { ["Idempotency-Key"] = key }); }
            catch (CliFailure e) when (e.Status == HttpStatusCode.NotFound) { throw None(template.ToString()); }
            var jobId = answer["jobId"]!.GetValue<Guid>();
            if (wait is null)
            {
                await context.Out.WriteLineAsync(jobId.ToString());
                return ExitCodes.Ok;
            }
            await context.Error.WriteLineAsync($"Job {jobId}");
            var waitArgs = new List<string> { jobId.ToString() };
            foreach (var opt in Connection.Global)
                if (a[opt] is { } val) { waitArgs.Add(opt); waitArgs.Add(val); }
            if (a["--timeout"] is { } t) { waitArgs.Add("--timeout"); waitArgs.Add(t); }
            if (a.Has("--pretty")) waitArgs.Add("--pretty");
            if (a.Has("--quiet")) waitArgs.Add("--quiet");
            return follow
                ? await FollowCommand.RunAsync(waitArgs, context)
                : await WaitCommand.RunAsync(waitArgs, context);
        }
    }

    private static async Task<Guid> FindAsync(TuttiApi api, string wanted)
    {
        if (Guid.TryParse(wanted, out var id)) return id;
        var (list, _) = await api.SendAsync(HttpMethod.Get, "/api/client/job-templates");
        var found = ((JsonArray)list).Where(t => string.Equals(t!["title"]!.GetValue<string>(), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        return found.Count switch
        {
            1 => found[0]!["id"]!.GetValue<Guid>(),
            0 => throw None(wanted),
            _ => throw CliFailure.Usage($"{found.Count} job templates are called {wanted}. Use the ID; tutti job-templates lists them."),
        };
    }

    private static CliFailure None(string wanted) =>
        new(ExitCodes.Refused, $"This token can start no job template {wanted}. The owner chooses them in Tutti, under Clients & network.");
}

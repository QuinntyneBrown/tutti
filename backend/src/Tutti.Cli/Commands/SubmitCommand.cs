using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tutti.Cli.Commands;

/// <summary>
/// <c>tutti submit &lt;prompt&gt;</c>, or <c>tutti submit -</c> for the prompt on standard input (L2-079): sends a job, titled with the prompt's first line, and prints only its ID. Any <c>waiting</c> message (L2-069) goes to
/// standard error. Without <c>--key</c> it makes a random key, which a retry after a lost answer sends again.
/// </summary>
public static class SubmitCommand
{
    public const int MaxTitle = 200;

    private static readonly HashSet<string> Options =
        ["--title", "--tier", "--format", "--schema", "--time-limit", "--key", "--callback", "--repo", "--timeout", .. Connection.Global];

    private static readonly HashSet<string> Flags = ["--local-only", "--external-only", "--wait", "--follow", .. WaitCommand.Flags];


    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "submit", Options, Flags);
        var draft = await DraftAsync(a, context);
        var follow = a.Has("--follow");
        if (follow && a.Has("--wait")) throw CliFailure.Usage("Use --wait or --follow, not both: --follow waits too.");
        var wait = a.Has("--wait") || follow ? WaitCommand.Read(a) : null;
        if (wait is null && (a.Has("--pretty") || a.Has("--quiet") || a["--timeout"] is not null))
            throw CliFailure.Usage("--pretty, --quiet and --timeout go with --wait or --follow.");
        var key = a["--key"] ?? $"tutti-{Guid.NewGuid():N}";
        var (api, _) = Connection.Open(a, context);
        using (api)
        {
            var (body, _) = await api.SendAsync(HttpMethod.Post, "/api/jobs", draft, new Dictionary<string, string> { ["Idempotency-Key"] = key });
            var id = body["jobId"]?.GetValue<string>();
            // L2-080 AC3, L2-083 AC4: with --wait or --follow, standard output is the job's output, so the ID goes to standard error.
            if (wait is not null)
            {
                await context.Error.WriteLineAsync($"Job {id}");
                return follow
                    ? await FollowCommand.FollowAsync(api, Guid.Parse(id!), wait, context)
                    : await WaitCommand.WaitAsync(api, Guid.Parse(id!), wait, context);
            }
            await context.Out.WriteLineAsync(id);
            if (body["waiting"]?["message"]?.GetValue<string>() is { Length: > 0 } waiting) await context.Error.WriteLineAsync(waiting);
        }
        return ExitCodes.Ok;
    }

    private static async Task<JsonObject> DraftAsync(Arguments a, CliContext context)
    {
        if (a.Words.Count == 0)
            throw CliFailure.Usage("Give the prompt: tutti submit \"<prompt>\", or tutti submit - to read it from standard input.");
        var prompt = a.Words is ["-"] ? await context.In.ReadToEndAsync() : string.Join(' ', a.Words);
        prompt = prompt.Trim();
        if (prompt.Length == 0) throw CliFailure.Usage("The prompt is empty.");

        var title = a["--title"]?.Trim() ?? FirstLine(prompt);
        var draft = new JsonObject { ["title"] = title, ["prompt"] = prompt };

        if (a.Has("--local-only") && a.Has("--external-only"))
            throw CliFailure.Usage("Use --local-only or --external-only, not both.");
        if (a.Has("--local-only")) draft["localOnly"] = true;
        if (a.Has("--external-only")) draft["externalOnly"] = true;

        if (Tier(a) is { } tier) draft["modelTier"] = tier;

        var format = a["--format"]?.ToLowerInvariant();
        if (format is not (null or "text" or "json")) throw CliFailure.Usage("--format is text or json.");
        if (a["--schema"] is { } schemaFile)
        {
            draft["output"] = new JsonObject { ["format"] = format ?? "json", ["schema"] = ReadSchema(schemaFile, context) };
        }
        else if (format is not null) draft["output"] = new JsonObject { ["format"] = format };

        if (a["--time-limit"] is { } limit)
            draft["timeLimitSeconds"] = Durations.ToSeconds(limit)
                ?? throw CliFailure.Usage("--time-limit is a number of seconds, or a duration such as 90s, 10m, 2h or 1h30m.");

        if (a["--repo"] is { } repo)
        {
            var (url, gitRef) = SplitRepository(repo);
            draft["repository"] = gitRef is null ? new JsonObject { ["url"] = url } : new JsonObject { ["url"] = url, ["ref"] = gitRef };
        }

        if (Callback(a, context) is { } callback) draft["callback"] = callback;
        return draft;
    }

    /// <summary><c>--tier frontier|deep-work|balanced|fast</c>; null without the option (L2-312).</summary>
    internal static string? Tier(Arguments a)
    {
        if (a["--tier"] is not { } raw) return null;
        var tier = raw.Trim().ToLowerInvariant();
        if (tier is not ("frontier" or "deep-work" or "balanced" or "fast"))
            throw CliFailure.Usage("--tier is frontier, deep-work, balanced or fast.");
        return tier;
    }

    /// <summary><c>--callback &lt;url&gt;</c> with its secret from the environment; null without the option.</summary>
    internal static JsonObject? Callback(Arguments a, CliContext context)
    {
        if (a["--callback"] is not { } url) return null;
        var secret = context.Environment("TUTTI_CALLBACK_SECRET");
        if (string.IsNullOrEmpty(secret))
            throw CliFailure.Usage("--callback needs the callback's secret in TUTTI_CALLBACK_SECRET, so it stays out of your shell's history.");
        return new JsonObject { ["url"] = url, ["secret"] = secret };
    }

    /// <summary>The prompt's first line that has text, cut at 200 characters.</summary>
    public static string FirstLine(string prompt)
    {
        var line = prompt.Split('\n').Select(l => l.Trim()).First(l => l.Length > 0);
        return line.Length <= MaxTitle ? line : line[..MaxTitle];
    }

    /// <summary>
    /// <c>&lt;url&gt;[@ref]</c>: the ref follows the last <c>@</c> in the URL's path, so the <c>git@</c> of an SSH address
    /// stays part of it.
    /// </summary>
    public static (string Url, string? Ref) SplitRepository(string repo)
    {
        var scheme = repo.IndexOf("://", StringComparison.Ordinal);
        var pathStart = scheme >= 0 ? repo.IndexOf('/', scheme + 3) : repo.IndexOf(':');
        var at = repo.LastIndexOf('@');
        if (pathStart < 0 || at <= pathStart || at == repo.Length - 1) return (repo, null);
        return (repo[..at], repo[(at + 1)..]);
    }

    private static JsonNode ReadSchema(string file, CliContext context)
    {
        string text;
        try
        {
            text = File.ReadAllText(Path.Combine(context.WorkingDirectory, file));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw CliFailure.Usage($"Can't read {file}: there is no such file.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw CliFailure.Usage($"Can't read {file}: {e.Message}");
        }
        try
        {
            return JsonNode.Parse(text) ?? throw CliFailure.Usage($"{file} holds null, not a JSON Schema.");
        }
        catch (JsonException e)
        {
            var message = e.Message;
            foreach (var cut in new[] { " Path:", " LineNumber:" })
                if (message.IndexOf(cut, StringComparison.Ordinal) is var i and > 0) message = message[..i];
            throw CliFailure.Usage($"{file} is not valid JSON (line {(e.LineNumber ?? 0) + 1}, column {(e.BytePositionInLine ?? 0) + 1}): {message.Trim()}");
        }
    }
}

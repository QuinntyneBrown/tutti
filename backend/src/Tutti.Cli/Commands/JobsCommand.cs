using System.Globalization;
using System.Text.Json.Nodes;

namespace Tutti.Cli.Commands;

/// <summary>
/// <c>tutti jobs [--status &lt;status&gt;]</c> (L2-079): the client's jobs, newest first, one a line with ID, status, the time it
/// was sent (local time) and title, under a header. With none, it says so on standard error and prints nothing.
/// </summary>
public static class JobsCommand
{
    private const int Page = 200;
    private static readonly HashSet<string> Options = ["--status", .. Connection.Global];

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "jobs", Options);
        if (a.Words.Count > 0) throw CliFailure.Usage($"tutti jobs takes no words; did you mean tutti jobs --status {a.Words[0]}?");
        var (api, _) = Connection.Open(a, context);
        var rows = new List<(string Id, string Status, string Created, string Title)>();
        using (api)
        {
            string? cursor = null;
            do
            {
                var query = $"/api/jobs?limit={Page}";
                if (a["--status"] is { } wanted) query += $"&status={Uri.EscapeDataString(wanted.Equals("working", StringComparison.OrdinalIgnoreCase) ? "active" : wanted)}";
                if (cursor is not null) query += $"&cursor={Uri.EscapeDataString(cursor)}";
                var (body, _) = await api.SendAsync(HttpMethod.Get, query);
                foreach (var item in body["items"] as JsonArray ?? [])
                {
                    var created = DateTimeOffset.Parse(item!["createdAt"]!.GetValue<string>(), CultureInfo.InvariantCulture).ToLocalTime();
                    rows.Add((item["jobId"]!.GetValue<string>(), (item["lifecycle"] ?? item["status"])!.GetValue<string>(),
                        created.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), item["title"]!.GetValue<string>()));
                }
                cursor = body["nextCursor"]?.GetValue<string>();
            } while (cursor is not null);
        }

        if (rows.Count == 0)
        {
            await context.Error.WriteLineAsync("No jobs.");
            return ExitCodes.Ok;
        }
        var status = Math.Max("STATUS".Length, rows.Max(r => r.Status.Length));
        await context.Out.WriteLineAsync($"{"ID",-36}  {"STATUS".PadRight(status)}  {"CREATED",-16}  TITLE");
        foreach (var r in rows) await context.Out.WriteLineAsync($"{r.Id,-36}  {r.Status.PadRight(status)}  {r.Created,-16}  {r.Title}");
        return ExitCodes.Ok;
    }
}

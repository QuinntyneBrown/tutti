using System.Text.Json;
using System.Text.RegularExpressions;
using Tutti.Node.Seams;

namespace Tutti.Node.Agents;

// L2-271. Keep only the classification. Reports can include account and session details.
internal static partial class AgentQuota
{
    internal enum State { Unknown, Available, Exhausted }

    internal readonly record struct Report(State State, DateTimeOffset? Reset = null);

    public static async Task<Report> CheckAsync(AgentProfile profile, AgentStatus status, IProcessRunner processes,
        string directory, TimeProvider time, CancellationToken ct)
    {
        if (!status.Installed || status.Path is null) return default;
        var claude = profile.ArgumentTemplate == AgentProfile.Claude.ArgumentTemplate;
        // Restrict /usage to versions known to support it as a zero-turn command.
        if (!Version.TryParse(status.Version?.Split(' ')[0], out var version) ||
            version < (claude ? new Version(2, 1, 358) : new Version(1, 6, 4)))
            return default;
        if (!claude && profile.ArgumentTemplate != AgentProfile.Antigravity.ArgumentTemplate) return default;
        string[] args = claude
            ? ["--dangerously-skip-permissions", "--no-session-persistence", "--output-format", "json", "-p", "/usage"]
            : ["--dangerously-skip-permissions", "usage", "--json"];
        var report = new System.Text.StringBuilder();
        var result = await processes.RunAsync(new ProcessSpec(status.Path, args, directory, AgentRegistry.ProbeTimeout), line =>
        {
            lock (report)
            {
                if (report.Length <= 65536) report.AppendLine(line);
            }
            return ValueTask.CompletedTask;
        }, ct);
        if (!result.Started || result.TimedOut || result.ExitCode != 0 || report.Length > 65536) return default;
        try
        {
            using var json = JsonDocument.Parse(report.ToString());
            return claude ? Claude(json.RootElement, time) : new Report(Antigravity(json.RootElement));
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return default;
        }
    }

    [GeneratedRegex(@"^Current (session|week \(all models\)):\s*(\d{1,3})% used\b[^\r\n]*", RegexOptions.Multiline)]
    private static partial Regex Window();

    private static Report Claude(JsonElement root, TimeProvider time)
    {
        if (root.GetProperty("num_turns").GetInt32() != 0 || root.GetProperty("is_error").GetBoolean()) return default;
        var windows = new HashSet<string>();
        var exhausted = false;
        var now = time.GetUtcNow();
        DateTimeOffset? reset = null;
        foreach (Match match in Window().Matches(root.GetProperty("result").GetString() ?? ""))
        {
            var used = int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (used == 100)
            {
                exhausted = true;
                if (UsageLimit.ResetTime(match.Value, now, time.LocalTimeZone) is { } at &&
                    at > now && at - now <= UsageLimit.Furthest && (reset is null || at > reset)) reset = at;
            }
            if (used < 100) windows.Add(match.Groups[1].Value);
        }
        if (exhausted) return new(State.Exhausted, reset);
        return windows.Count == 2 ? new(State.Available) : default;
    }

    private static State Antigravity(JsonElement root)
    {
        var command = root.GetProperty("command");
        if (root.GetProperty("status").GetString() != "SUCCESS" || command.GetProperty("name").GetString() != "usage")
            return default;
        var groups = command.GetProperty("data").GetProperty("groups");
        if (groups.GetArrayLength() == 0) return default;
        var spent = 0;
        foreach (var group in groups.EnumerateArray())
        {
            bool weekly = false, session = false, empty = false;
            foreach (var bucket in group.GetProperty("buckets").EnumerateArray())
            {
                var remaining = bucket.GetProperty("remaining_fraction").GetDouble();
                if (remaining is < 0 or > 1) return default;
                empty |= remaining == 0;
                var window = bucket.GetProperty("window").GetString();
                weekly |= window == "weekly";
                session |= window == "5h";
            }
            if (!weekly || !session) return default;
            if (empty) spent++;
        }
        return spent == 0 ? State.Available : spent == groups.GetArrayLength() ? State.Exhausted : State.Unknown;
    }
}

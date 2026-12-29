using System.Globalization;
using System.Text.RegularExpressions;

namespace Tutti.Node.Agents;

/// <summary>
/// Reads an agent's own message that its usage limit is reached (L2-271). Vendors don't document the wording, so each
/// known message is a pattern with a fixture in the tests; anything else is an ordinary failure.
/// </summary>
public static partial class UsageLimit
{
    /// <summary>A reset further away than this is not believed.</summary>
    internal static readonly TimeSpan Furthest = TimeSpan.FromDays(35);

    [GeneratedRegex("""
        \b(hit|reached)\ your\ [\w\s-]{0,30}limit\b      # Claude Code, Codex, Copilot
        | \busage\ limit\ reached\b                      # Claude Code, older
        | \bexceeded\ your\ [\w\s-]{0,30}(allowance|quota)\b # Copilot
        | \brequest\ was\ rate-limited\b | \buser_\w*rate_limited\b
        | \bRESOURCE_EXHAUSTED\b | \bresource\ has\ been\ exhausted\b | \bquota\ reached\b # Antigravity
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Reached();

    [GeneratedRegex(@"limit reached\|(\d{10})\b", RegexOptions.IgnoreCase)]
    private static partial Regex Epoch();

    [GeneratedRegex(@"\b(?:resets?|try again) in ((?:\d+\s*[a-z]+[\s,]*(?:and\s+)?)+)", RegexOptions.IgnoreCase)]
    private static partial Regex After();

    [GeneratedRegex(@"(\d+)\s*(d|h|m|s)", RegexOptions.IgnoreCase)]
    private static partial Regex Part();

    [GeneratedRegex(@"\b(?:resets?|try again)(?: at)? (?:(?<month>[a-z]{3,9})\.? (?<day>\d{1,2})(?:st|nd|rd|th)?(?:,? (?<year>\d{4}))?,?(?: at)? )?(?<hour>\d{1,2})(?::(?<minute>\d{2}))?\s*(?<half>[ap]m)(?: \((?<zone>[\w/+-]+)\))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex At();

    /// <summary>Whether the last lines of a failed run say the limit is reached, and when it resets if they say that too.</summary>
    public static bool Read(string output, DateTimeOffset now, TimeZoneInfo local, out DateTimeOffset? resets)
    {
        resets = null;
        var end = string.Join('\n', output.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).TakeLast(10));
        if (!Reached().IsMatch(end)) return false;
        if (ResetTime(end, now, local) is { } at && at > now && at - now < Furthest) resets = at;
        return true;
    }

    internal static DateTimeOffset? ResetTime(string text, DateTimeOffset now, TimeZoneInfo local)
    {
        if (Epoch().Match(text) is { Success: true } epoch)
            return DateTimeOffset.FromUnixTimeSeconds(long.Parse(epoch.Groups[1].Value, CultureInfo.InvariantCulture));
        if (After().Match(text) is { Success: true } after)
        {
            double seconds = 0;
            foreach (Match part in Part().Matches(after.Groups[1].Value))
                seconds += double.Parse(part.Groups[1].Value, CultureInfo.InvariantCulture)
                    * char.ToLowerInvariant(part.Groups[2].Value[0]) switch { 'd' => 86_400, 'h' => 3600, 'm' => 60, _ => 1 };
            return seconds is > 0 and < 1e8 ? now.AddSeconds(seconds) : null;
        }
        if (At().Match(text) is not { Success: true } at) return null;

        if (at.Groups["zone"] is { Success: true } named && !TimeZoneInfo.TryFindSystemTimeZoneById(named.Value, out local!)) return null;
        var today = TimeZoneInfo.ConvertTime(now, local);
        var hour = int.Parse(at.Groups["hour"].Value, CultureInfo.InvariantCulture) % 12
            + (at.Groups["half"].Value.StartsWith("p", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
        var minute = at.Groups["minute"].Success ? int.Parse(at.Groups["minute"].Value, CultureInfo.InvariantCulture) : 0;
        if (minute > 59) return null;
        var date = today.Date;
        var step = 1; // the next day with this time
        if (at.Groups["month"].Success)
        {
            var year = at.Groups["year"].Success ? int.Parse(at.Groups["year"].Value, CultureInfo.InvariantCulture) : today.Year;
            if (!DateTime.TryParseExact($"{at.Groups["month"].Value[..3]} {at.Groups["day"].Value} {year}", "MMM d yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date)) return null;
            step = 0;
            if (!at.Groups["year"].Success && date < today.Date.AddDays(-1)) date = date.AddYears(1);
        }
        var clock = date.AddHours(hour).AddMinutes(minute);
        if (clock <= today.DateTime) clock = clock.AddDays(step);
        return new DateTimeOffset(clock, local.GetUtcOffset(clock)).ToUniversalTime();
    }
}

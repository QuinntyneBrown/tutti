using System.Text.RegularExpressions;

namespace Tutti.Cli;

/// <summary>A time limit as seconds (<c>600</c>) or a duration (<c>90s</c>, <c>10m</c>, <c>2h</c>, <c>1h30m</c>) (L2-079).</summary>
public static partial class Durations
{
    [GeneratedRegex(@"^(?:(\d+)h)?(?:(\d+)m)?(?:(\d+)s)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Duration();

    public static int? ToSeconds(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return null;
        if (text.All(char.IsAsciiDigit)) return int.TryParse(text, out var plain) ? plain : null;
        var match = Duration().Match(text);
        if (!match.Success) return null;
        long total = 0;
        foreach (var (group, unit) in new[] { (1, 3600), (2, 60), (3, 1) })
            if (match.Groups[group].Success)
                total += long.Parse(match.Groups[group].Value) * unit;
        return total is > 0 and <= int.MaxValue ? (int)total : null;
    }
}

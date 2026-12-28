using System.Text.RegularExpressions;
using Tutti.Node.Ledger;

namespace Tutti.Node.Jobs;

/// <summary>
/// The GitHub repository a job works on, as <c>owner/name</c> (L2-308): its repository field when set, else the one its
/// prompt names by GitHub address or local checkout. Only the owner and name ever come out, so no credential can.
/// </summary>
public static partial class TargetRepository
{
    private const int MaxPaths = 40;
    private const int MaxConfigBytes = 1024 * 1024;

    /// <summary>First segments on github.com that are pages of the site, not owners.</summary>
    private static readonly HashSet<string> SitePages = new(StringComparer.OrdinalIgnoreCase)
    {
        "about", "apps", "collections", "enterprise", "features", "login", "marketplace", "notifications", "orgs",
        "pricing", "settings", "sponsors", "topics", "users",
    };

    private const string Host = @"(?:(?:https?|ssh|git)://(?:[^\s/""'`<>]*@)?(?:www\.)?github\.com(?::\d+)?/|(?:[\w.-]+@)?(?:www\.)?github\.com:";
    private const string Name = @"(?<owner>[A-Za-z0-9-]{1,39})/(?<name>[A-Za-z0-9_.-]{1,104})";

    /// <summary>A whole repository address, as a repository field or a git remote holds it.</summary>
    [GeneratedRegex(@"\A" + Host + ")" + Name + @"/?\z", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    /// <summary>A GitHub address anywhere in a prompt, also without a scheme.</summary>
    [GeneratedRegex(@"(?<![\w./-])" + Host + @"|(?:www\.)?github\.com/)" + Name, RegexOptions.IgnoreCase)]
    private static partial Regex Mention();

    [GeneratedRegex(@"\b[a-z][a-z0-9+.-]*://[^\s""'`<>]*", RegexOptions.IgnoreCase)]
    private static partial Regex AnyUrl();

    /// <summary>A path in quotes or backticks, which may hold spaces.</summary>
    [GeneratedRegex(@"([""'`])(?<path>(?:[A-Za-z]:[\\/]|~[\\/]|/)[^\r\n""'`]*)\1")]
    private static partial Regex QuotedPath();

    [GeneratedRegex(@"(?<![\w.~/\\-])(?<path>(?:[A-Za-z]:[\\/]|~[\\/]|/)[^\s""'`<>|*?]*)")]
    private static partial Regex BarePath();

    [GeneratedRegex(@"(?::\d+)+\z")]
    private static partial Regex LineNumber();

    [GeneratedRegex(@"\A\s*\[\s*remote\s+""(?<name>[^""]*)""\s*\]")]
    private static partial Regex RemoteSection();

    [GeneratedRegex(@"\A\s*url\s*=\s*""?(?<url>[^""]*?)""?\s*\z", RegexOptions.IgnoreCase)]
    private static partial Regex UrlSetting();

    /// <param name="self">This computer. A path in the prompt is read only when the job ran here, or waits here.</param>
    /// <param name="home">The user's folder: what <c>~</c> stands for, and never itself taken as a checkout.</param>
    public static string? Of(JobState job, Guid self, string home)
    {
        if (job.Draft.Repository is { } repository) return OnGitHub(Address().Match(repository.Url.Trim()));

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prompt = job.Draft.Prompt;
        foreach (Match mention in Mention().Matches(prompt))
            if (OnGitHub(mention) is { } name) found.Add(name);

        if ((job.Node ?? job.CreatedBy) == self)
            foreach (var path in PathsIn(prompt).Distinct().Take(MaxPaths))
                if (CheckoutOf(path, home) is { } checkout) found.Add(checkout);

        // A checkout that is not on GitHub is kept as ':' and its folder, so that it counts as another repository.
        return found.Count == 1 && !found.First().StartsWith(':') ? found.First() : null;
    }

    private static string? OnGitHub(Match match)
    {
        if (!match.Success) return null;
        var owner = match.Groups["owner"].Value;
        var name = match.Groups["name"].Value.TrimEnd('.');
        if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return SitePages.Contains(owner) || name is "" or "." or ".." ? null : $"{owner}/{name}";
    }

    private static IEnumerable<string> PathsIn(string prompt)
    {
        var text = AnyUrl().Replace(prompt, " ");
        foreach (Match quoted in QuotedPath().Matches(text)) yield return quoted.Groups["path"].Value;
        foreach (Match bare in BarePath().Matches(QuotedPath().Replace(text, " ")))
            yield return LineNumber().Replace(bare.Groups["path"].Value.TrimEnd('.', ',', ';', ':', '!', ')', ']', '}'), "");
    }

    /// <summary>The repository of the checkout that holds <paramref name="path"/>, or null when none does.</summary>
    private static string? CheckoutOf(string path, string home)
    {
        if (path.StartsWith('~')) path = home + path[1..];
        try
        {
            // A network path would make this computer sign in to whatever server the prompt names.
            if (IsNetworkPath(path) || !Path.IsPathFullyQualified(path)) return null;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            home = Path.TrimEndingDirectorySeparator(Path.GetFullPath(home));
            for (var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); folder is not null; folder = Path.GetDirectoryName(folder))
            {
                if (folder.Equals(home, comparison)) return null;
                var git = Path.Combine(folder, ".git");
                if (Directory.Exists(git) || File.Exists(git)) return RemoteOf(folder, git) ?? $":{folder}";
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
        }
        return null;
    }

    private static bool IsNetworkPath(string path) => path.Length > 1 && path[0] is '/' or '\\' && path[1] is '/' or '\\';

    /// <summary>The GitHub repository of <c>origin</c>, or of the only remote, read from the config without running git.</summary>
    private static string? RemoteOf(string folder, string git)
    {
        if (File.Exists(git))
        {
            // A worktree or submodule: .git is a file that names the real folder.
            var line = ReadSmall(git)?.Trim();
            if (line is null || !line.StartsWith("gitdir:", StringComparison.Ordinal)) return null;
            git = line["gitdir:".Length..].Trim();
            if (IsNetworkPath(git)) return null;
            git = Path.GetFullPath(git, folder);
            var common = Path.Combine(git, "commondir");
            if (File.Exists(common) && ReadSmall(common)?.Trim() is { } shared && !IsNetworkPath(shared))
                git = Path.GetFullPath(shared, git);
        }

        var remotes = new Dictionary<string, string>(StringComparer.Ordinal);
        string? remote = null;
        foreach (var line in (ReadSmall(Path.Combine(git, "config")) ?? "").Split('\n'))
        {
            if (line.TrimStart().StartsWith('[')) remote = RemoteSection().Match(line) is { Success: true } s ? s.Groups["name"].Value : null;
            else if (remote is not null && UrlSetting().Match(line) is { Success: true } url) remotes.TryAdd(remote, url.Groups["url"].Value);
        }

        var address = remotes.GetValueOrDefault("origin") ?? (remotes.Count == 1 ? remotes.Values.First() : null);
        return address is null ? null : OnGitHub(Address().Match(address));
    }

    private static string? ReadSmall(string file)
    {
        var info = new FileInfo(file);
        return info.Exists && info.Length <= MaxConfigBytes ? File.ReadAllText(file) : null;
    }
}

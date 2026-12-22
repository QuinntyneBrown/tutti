// Traces to: L2-084 (AC3, AC4: the client API reference)
using System.Text.RegularExpressions;
using Tutti.Acceptance.Support;
using Tutti.Node.Clients;

namespace Tutti.Acceptance;

/// <summary>
/// <c>docs/client-api/README.md</c> (L2-084): its links lead somewhere, it lists every error a client route can give
/// and describes every client route, and the repository's README links to it. Links to other sites are not fetched.
/// </summary>
public sealed partial class ClientApiReferenceTests
{
    private static readonly string Root = DocsNode.RepoRoot();
    private static readonly string ReferencePath = Path.Combine(Root, "docs", "client-api", "README.md");

    private static string Reference => File.Exists(ReferencePath) ? File.ReadAllText(ReferencePath) : "";

    [GeneratedRegex(@"(?<!!)\[[^\]]*\]\(([^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^#{1,6}\s+(.*?)\s*$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\|\s*`?(\d{3})`?\s*\|", RegexOptions.Multiline)]
    private static partial Regex StatusRow();

    /// <summary>A heading's anchor as GitHub makes it: lower case, punctuation dropped, spaces to hyphens.</summary>
    internal static string Anchor(string heading)
    {
        var text = Regex.Replace(heading.ToLowerInvariant().Replace("`", ""), @"[^\p{L}\p{N}\s_-]", "");
        return text.Replace(' ', '-');
    }

    private static string Section(string markdown, string heading)
    {
        markdown = markdown.ReplaceLineEndings("\n");
        var start = markdown.IndexOf($"\n## {heading}\n", StringComparison.Ordinal);
        if (start < 0) return "";
        var end = markdown.IndexOf("\n## ", start + 4, StringComparison.Ordinal);
        return end < 0 ? markdown[start..] : markdown[start..end];
    }

    // L2-084 AC3
    [Fact]
    public void No_link_in_the_reference_is_broken()
    {
        Assert.True(File.Exists(ReferencePath), "docs/client-api/README.md is missing.");
        var broken = new List<string>();
        foreach (Match m in Link().Matches(Reference))
        {
            var target = m.Groups[1].Value;
            if (target.StartsWith("http://", StringComparison.Ordinal) || target.StartsWith("https://", StringComparison.Ordinal) || target.StartsWith("mailto:", StringComparison.Ordinal))
                continue;
            var (file, anchor) = target.Split('#', 2) is [var f, var a] ? (f, a) : (target, null);
            var path = file.Length == 0 ? ReferencePath : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ReferencePath)!, Uri.UnescapeDataString(file)));
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                broken.Add($"{target}: no such file");
                continue;
            }
            if (anchor is null || !path.EndsWith(".md", StringComparison.Ordinal)) continue;
            var anchors = Heading().Matches(File.ReadAllText(path)).Select(h => Anchor(h.Groups[1].Value)).ToHashSet();
            if (!anchors.Contains(anchor)) broken.Add($"{target}: no heading #{anchor}");
        }
        Assert.True(broken.Count == 0, string.Join("\n", broken));
    }

    // L2-084 AC3: every status a client route can answer, and every error code, is in the Errors section.
    [Fact]
    public void The_reference_lists_every_error_a_client_route_can_give()
    {
        var errors = Section(Reference, "Errors");
        Assert.True(errors.Length > 0, "The reference has no Errors section.");
        var listed = StatusRow().Matches(errors).Select(m => int.Parse(m.Groups[1].Value)).ToHashSet();
        var document = OpenApiDocument.Load(Path.Combine(Root, "docs", "client-api", "openapi.yaml"));
        var answered = document.Operations().SelectMany(o => o.Statuses).Where(s => s >= 400).ToHashSet();
        Assert.True(answered.IsSubsetOf(listed), $"Not in the Errors table: {string.Join(", ", answered.Except(listed).Order())}");

        var missingCodes = ClientProblemCodes.All.Where(c => !errors.Contains($"`{c}`", StringComparison.Ordinal)).ToList();
        Assert.True(missingCodes.Count == 0, $"Codes not in the Errors section: {string.Join(", ", missingCodes)}");

        // openapi.yaml lists the same codes.
        var documented = document.Root["components"]!["schemas"]!["Problem"]!["properties"]!["code"]!["enum"]!.AsArray()
            .Select(c => c!.GetValue<string>()).Order().ToList();
        Assert.Equal(ClientProblemCodes.All.Order().ToList(), documented);
    }

    // L2-084: every client route has its own part of the reference.
    [Fact]
    public void The_reference_describes_every_client_route()
    {
        var headings = Heading().Matches(Reference).Select(h => h.Groups[1].Value.Replace("`", "")).ToHashSet();
        var missing = ClientRoutes.All.Where(r => !headings.Contains(r)).ToList();
        Assert.True(missing.Count == 0, $"No heading for: {string.Join(", ", missing)}");
    }

    // L2-084 AC4
    [Fact]
    public void The_repository_readme_links_to_the_reference()
    {
        var readme = File.ReadAllText(Path.Combine(Root, "README.md"));
        var targets = Link().Matches(readme).Select(m => m.Groups[1].Value.Split('#')[0].TrimEnd('/')).ToList();
        Assert.True(targets.Any(t => t is "docs/client-api/README.md" or "docs/client-api" or "./docs/client-api/README.md"),
            "README.md does not link to docs/client-api/README.md.");
    }
}

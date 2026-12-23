using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tutti.Node.Seams;

namespace Tutti.Node.Api;

internal static class GitHubRepositories
{
    private const string Query = """
        query($owner:String!, $after:String) {
          repositoryOwner(login:$owner) {
            repositories(first:100, after:$after, ownerAffiliations:OWNER, orderBy:{field:CREATED_AT,direction:DESC}) {
              nodes { nameWithOwner }
              pageInfo { hasNextPage endCursor }
            }
          }
        }
        """;

    public static async Task<IResult> Page(string owner, string? after, IProcessRunner runner, HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (owner.Length is < 1 or > 39 || !Regex.IsMatch(owner, @"\A[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*\z") ||
            after is { Length: > 512 } || after != null && !Regex.IsMatch(after, @"\A[A-Za-z0-9_+/=-]+\z"))
            return Results.BadRequest();

        List<string> args = ["api", "--hostname", "github.com", "graphql", "-f", "query=" + Query, "-f", "owner=" + owner];
        if (after != null) args.AddRange(["-f", "after=" + after]);
        var output = new StringBuilder();
        var result = await runner.RunAsync(new ProcessSpec("gh", args, null, TimeSpan.FromSeconds(20)),
            line => { output.AppendLine(line); return ValueTask.CompletedTask; }, context.RequestAborted);
        if (result.ExitCode != 0 || result.TimedOut) return Results.StatusCode(503);

        try
        {
            using var document = JsonDocument.Parse(output.ToString());
            var page = document.RootElement.GetProperty("data").GetProperty("repositoryOwner").GetProperty("repositories");
            var info = page.GetProperty("pageInfo");
            var names = page.GetProperty("nodes").EnumerateArray()
                .Select(node => node.GetProperty("nameWithOwner").GetString())
                .Where(name => name != null && name.StartsWith(owner + "/", StringComparison.OrdinalIgnoreCase)
                    && Regex.IsMatch(name[(owner.Length + 1)..], @"\A[A-Za-z0-9_.-]+\z")).ToArray();
            var next = info.GetProperty("hasNextPage").GetBoolean() ? info.GetProperty("endCursor").GetString() : null;
            return Results.Ok(new { names, next });
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return Results.StatusCode(503);
        }
    }
}

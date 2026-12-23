// Traces to: L2-256 AC2, AC4
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class GitHubRepositoriesTests
{
    // L2-256 AC2, AC4
    [Fact]
    public async Task Only_the_owner_can_page_owned_GitHub_repositories()
    {
        await using var node = new TestNode();
        const string path = "/api/github/repositories?owner=Studio";
        using var guest = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(path)).StatusCode);
        using var client = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "/bad")).StatusCode);
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        runner.Script = (spec, _) => Task.FromResult(FakeProcessRunner.Exit(0,
            """{"data":{"repositoryOwner":{"repositories":{"nodes":[{"nameWithOwner":"studio/private"},{"nameWithOwner":"other/repo"}],"pageInfo":{"hasNextPage":true,"endCursor":"next=="}}}}}"""));
        var page = await client.GetFromJsonAsync<JsonElement>(path + "&after=start%3D");
        Assert.Equal("studio/private", Assert.Single(page.GetProperty("names").EnumerateArray()).GetString());
        Assert.Equal("next==", page.GetProperty("next").GetString());
        var args = Assert.Single(runner.Runs, r => r.FileName == "gh").Arguments;
        Assert.Contains("after=start=", args);
        Assert.Contains("owner=Studio", args);
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(1, "private failure"));
        var failed = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.DoesNotContain("private failure", await failed.Content.ReadAsStringAsync());
    }
}

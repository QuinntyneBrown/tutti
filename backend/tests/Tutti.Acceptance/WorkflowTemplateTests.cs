// Traces to: L2-091
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string Templates = Url + "/templates";

    [Fact]
    public async Task Templates_survive_restart_without_creating_jobs_and_runs_outlive_the_template()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-templates-");
        try
        {
            var first = Card(1);
            first["repository"] = new JsonObject { ["url"] = "https://example.org/repo", ["ref"] = "dev" };
            first["pushBranch"] = true;
            var request = Request(first, Card(2, 1));
            request["revision"] = 0;
            var uri = $"{Templates}/{request["id"]!.GetValue<Guid>()}";
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var response = await owner.PostAsJsonAsync(Templates, request);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
                Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
            }

            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            var list = (await client.GetFromJsonAsync<JsonArray>(Templates))!;
            Assert.Equal(2, list.Count);
            Assert.Equal(2, list[0]!["count"]!.GetValue<int>());
            Assert.Equal("Invoice export", list[0]!["title"]!.ToString());
            Assert.Null(list[0]!["definition"]);
            var copy = (await client.GetFromJsonAsync<JsonObject>(uri))!;
            Assert.Equal(1, copy["revision"]!.GetValue<int>());
            Assert.Null(copy["jobs"]);
            var cards = copy["definition"]!["cards"]!;
            Assert.True(JsonNode.DeepEquals(first, cards[0]));
            Assert.Equal(1, cards[1]!["after"]![0]!.GetValue<int>());
            var runRequest = new JsonObject { ["id"] = Guid.NewGuid(), ["definition"] = copy["definition"]!.DeepClone() };
            runRequest["definition"]!["cards"]![0]!["prompt"] = "A new prompt";
            var run = await Start(client, runRequest);
            Assert.True(JsonNode.DeepEquals(copy, await client.GetFromJsonAsync<JsonObject>(uri)));
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(uri + "?revision=1")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(uri)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/{run["id"]}")).StatusCode);
            OnlyBundledTemplate((await client.GetFromJsonAsync<JsonArray>(Templates))!);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Template_retries_are_safe_and_stale_edits_or_deletes_do_not_clobber_a_newer_revision()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var body = Request(Card(1));
        body["revision"] = 0;
        var uri = $"{Templates}/{body["id"]!.GetValue<Guid>()}";
        async Task<int> Save()
        {
            var response = await client.PostAsJsonAsync(Templates, body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonObject>())!["revision"]!.GetValue<int>();
        }
        Assert.All(await Task.WhenAll(Save(), Save()), x => Assert.Equal(1, x));
        body["revision"] = 1;
        body["definition"]!["title"] = "Updated";
        Assert.Equal(2, await Save());
        Assert.Equal(2, await Save());
        body["definition"]!["title"] = "Stale";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Templates, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync(uri + "?revision=1")).StatusCode);
        Assert.Equal("Updated", (await client.GetFromJsonAsync<JsonObject>(uri))!["definition"]!["title"]!.ToString());
        body["id"] = Guid.NewGuid();
        body["revision"] = 0;
        Assert.Equal(1, await Save());
        Assert.Equal(3, (await client.GetFromJsonAsync<JsonArray>(Templates))!.Count);
        node.Services.GetRequiredService<LedgerStore>().ClearAll();
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Templates))!);
    }

    [Fact]
    public async Task Templates_accept_only_valid_owner_definitions()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.GetAsync(Templates)).StatusCode);
        node.JoinFactory(Factory);
        var other = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync(Templates)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(Templates, Request(Card(1)))).StatusCode);
        var token = await owner.PostAsJsonAsync("/api/client-tokens", new { name = "Template test" });
        other.DefaultRequestHeaders.Authorization = new("Bearer", (await token.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Templates)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"{Templates}/{Guid.NewGuid()}?revision=1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, Request(Card(1, 2), Card(2, 1)))).StatusCode);
        var huge = Card(1);
        huge["prompt"] = new string('z', 1024 * 1024);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await owner.PostAsJsonAsync(Templates, Request(huge))).StatusCode);
        var withJobs = Request(Card(1));
        withJobs["jobs"] = new JsonArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, withJobs)).StatusCode);
        OnlyBundledTemplate((await owner.GetFromJsonAsync<JsonArray>(Templates))!);
    }
}

// Traces to: L2-091 AC6
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Storage;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string SoftwareDevelopment = "Software Development";

    private static void OnlyBundledTemplate(JsonArray list)
    {
        var item = Assert.Single(list)!;
        Assert.Equal(SoftwareDevelopment, item["title"]!.ToString());
        Assert.Equal(13, item["count"]!.GetValue<int>());
        Assert.Equal(1, item["revision"]!.GetValue<int>());
    }

    [Fact]
    public async Task Software_Development_is_installed_and_refreshed_without_running_or_losing_edits()
    {
        var file = Path.Combine(DocsNode.RepoRoot(), "docs", "workflows", "software-development.workflow.json");
        var expected = JsonNode.Parse(await File.ReadAllTextAsync(file));
        var dir = Directory.CreateTempSubdirectory("tutti-bundle-");
        try
        {
            string id;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                var list = (await client.GetFromJsonAsync<JsonArray>(Templates))!;
                OnlyBundledTemplate(list);
                id = list[0]!["id"]!.ToString();
                Assert.True(JsonNode.DeepEquals(expected, await client.GetFromJsonAsync<JsonObject>($"{Templates}/{id}/download")));
                Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Url))!);
                Assert.Empty((await client.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
                NextDeployment(node);
            }
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                OnlyBundledTemplate((await client.GetFromJsonAsync<JsonArray>(Templates))!);
                var draft = (await client.GetFromJsonAsync<JsonObject>($"{Templates}/{id}"))!;
                draft["definition"]!["cards"]![0]!["title"] = "My local change";
                (await client.PostAsJsonAsync(Templates, draft)).EnsureSuccessStatusCode();
            }
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                Assert.Equal(2, Assert.Single((await client.GetFromJsonAsync<JsonArray>(Templates))!)!["revision"]!.GetValue<int>());
                NextDeployment(node);
            }
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                var list = (await client.GetFromJsonAsync<JsonArray>(Templates))!;
                Assert.Equal(2, list.Count);
                var original = list.Single(t => t!["title"]!.ToString() == SoftwareDevelopment)!;
                Assert.Equal(id, original["id"]!.ToString());
                Assert.Equal(3, original["revision"]!.GetValue<int>());
                Assert.True(JsonNode.DeepEquals(expected, await client.GetFromJsonAsync<JsonObject>($"{Templates}/{id}/download")));
                var copy = list.Single(t => t!["id"]!.ToString() != id)!;
                var saved = await client.GetFromJsonAsync<JsonObject>($"{Templates}/{copy["id"]}");
                Assert.Equal("My local change", saved!["definition"]!["cards"]![0]!["title"]!.ToString());
                Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Url))!);
            }
        }
        finally { dir.Delete(true); }

        static void NextDeployment(TestNode node)
        {
            using var db = node.Services.GetRequiredService<NodeDatabase>().Open();
            NodeDatabase.Execute(db, "UPDATE workflow_bundle SET version = 'previous';");
        }
    }
}

// Traces to: L2-285 (AC6: tutti workflows and tutti start)
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary><c>tutti workflows</c>, <c>tutti start</c> and <c>tutti wait --run</c> against a node on a real port (L2-285).</summary>
public sealed class TuttiWorkflowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-start-").FullName;
    private string _url = "", _token = "";
    private Guid _workflow;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<WorkingNode> NodeAsync(bool accepting = true)
    {
        var node = await WorkingNode.StartAsync(accepting: accepting, setup: n => _url = n.OnRealPort());
        (_token, var id) = await JobEventStreamTests.TokenAsync(node.Node, "Laptop CLI");
        var definition = Definition(Card(1), Card(2, 1));
        definition["cards"]![0]!["prompt"] = "Prepare the gallery for {{client}}.";
        definition["parameters"] = new JsonArray(new JsonObject { ["name"] = "client" }, new JsonObject { ["name"] = "style", ["defaultValue"] = "plain" });
        _workflow = Guid.NewGuid();
        await node.PostAsync("/api/workflows/templates", new { id = _workflow, definition, revision = 0 });
        Assert.True((await node.Client.PatchAsJsonAsync($"/api/client-tokens/{id}", new { workflows = new[] { _workflow } })).IsSuccessStatusCode);
        return node;
    }

    private Task<TuttiCliTests.Run> TuttiAsync(params string[] args) =>
        TuttiCliTests.TuttiAsync(args, new Dictionary<string, string> { ["TUTTI_TOKEN"] = _token, ["TUTTI_URL"] = _url }, _folder);

    private static async Task<T> MovingAsync<T>(WorkingNode node, Task<T> work)
    {
        await node.EventuallyAsync(() => work.IsCompleted);
        return await work;
    }

    [Fact]
    public async Task It_lists_the_allowed_workflows_and_starts_one_by_title()
    {
        await using var node = await NodeAsync(accepting: false);
        var list = await TuttiAsync("workflows");
        Assert.Contains($"{_workflow}  Invoice export  client [style]", list.Out);

        var started = await TuttiAsync("start", "invoice export", "--param", "client=A=B studio", "--param=style=sepia", "--key", "one");
        Assert.True(started.Exit == 0, started.Err);
        var run = Guid.Parse(started.Out.Trim());
        Assert.Equal("Prepare the gallery for A=B studio.", (await node.JobAsync(run, 1)).Draft.Prompt);
        Assert.Equal(started.Out, (await TuttiAsync("start", _workflow.ToString(), "--param", "client=A=B studio", "--param=style=sepia", "--key", "one")).Out);

        var missing = await TuttiAsync("start", "Invoice export");
        Assert.Equal(4, missing.Exit);
        Assert.Contains("parameters.client", missing.Err);
        Assert.Equal(4, (await TuttiAsync("start", "Another one")).Exit);
        Assert.Equal(2, (await TuttiAsync("start", "Invoice export", "--param", "client")).Exit);

        var late = await TuttiAsync("wait", "--run", run.ToString(), "--timeout", "1s");
        Assert.Equal(7, late.Exit);
        Assert.Equal(4, (await TuttiAsync("wait", "--run", Guid.NewGuid().ToString())).Exit);
    }

    [Fact]
    public async Task Waiting_and_following_end_as_for_jobs()
    {
        await using var node = await NodeAsync();
        var done = await MovingAsync(node, TuttiAsync("start", "Invoice export", "--param", "client=Harbour", "--follow"));
        Assert.True(done.Exit == 0, done.Err);
        Assert.Equal("Succeeded", JsonNode.Parse(done.Out)!["status"]!.GetValue<string>());
        Assert.Contains("1. Job 1: Done", done.Err);
        Assert.Contains("2. Job 2: Done", done.Err);

        node.Agent.Script = Answers("TUTTI_FAILED\nNo photos.");
        node.Agent.Evaluate = _ => """[{"criterion":0,"outcome":"descope","evidence":"Photos were destroyed and no backups exist"}]""";
        var reduced = await MovingAsync(node, TuttiAsync("start", "Invoice export", "--param", "client=Harbour", "--wait"));
        Assert.Equal(0, reduced.Exit);
        Assert.Equal("Done", JsonNode.Parse(reduced.Out)!["lifecycle"]!.GetValue<string>());
        Assert.DoesNotContain("1. Job 1", reduced.Err);

        await node.SetAsync(new { accepting = false });
        var run = Guid.Parse((await TuttiAsync("start", "Invoice export", "--param", "client=Harbour")).Out.Trim());
        await node.PostAsync($"/api/workflows/{run}/stop");
        Assert.Equal(6, (await TuttiAsync("follow", "--run", run.ToString())).Exit);
    }
}

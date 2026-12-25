// Traces to: L2-285 (AC1-AC8: clients start saved workflows)
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Clients;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>A client token starts the saved workflows that the owner chose for it, and follows those runs (L2-285).</summary>
public sealed class ClientWorkflowTests
{
    private const string Secret = "0123456789abcdef0123";

    private static async Task<(HttpClient Http, Guid Id)> ClientAsync(WorkingNode node, string name = "Studio app", params Guid[] workflows)
    {
        var (token, id) = await JobEventStreamTests.TokenAsync(node.Node, name);
        if (workflows.Length > 0) await AllowAsync(node, id, workflows);
        var http = node.Node.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (http, id);
    }

    private static async Task AllowAsync(WorkingNode node, Guid client, params Guid[] workflows)
    {
        var response = await node.Client.PatchAsJsonAsync($"/api/client-tokens/{client}", new { workflows });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> SaveAsync(WorkingNode node, JsonObject definition)
    {
        var id = Guid.NewGuid();
        await node.PostAsync("/api/workflows/templates", new { id, definition, revision = 0 });
        return id;
    }

    /// <summary>A workflow with one shared parameter without a default, one with, and one of step 2.</summary>
    private static JsonObject Gallery()
    {
        var (first, second) = (Card(1), Card(2, 1));
        first["prompt"] = "Prepare the gallery for {{client}} in {{style}}.";
        second["prompt"] = "Tag the album {{job.album}}.";
        second["parameters"] = new JsonArray(new JsonObject { ["name"] = "album" });
        var definition = Definition(first, second);
        definition["parameters"] = new JsonArray(new JsonObject { ["name"] = "client" }, new JsonObject { ["name"] = "style", ["defaultValue"] = "black and white" });
        return definition;
    }

    private static async Task<HttpResponseMessage> StartAsync(HttpClient http, Guid workflow, object? body = null, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/client/workflows/{workflow}/runs") { Content = JsonContent.Create(body ?? new { }) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await http.SendAsync(request);
    }

    private static async Task<JsonNode> OkAsync(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode}: {text}");
        return JsonNode.Parse(text)!;
    }

    private static async Task<Guid> RunOfAsync(HttpResponseMessage response) =>
        (await OkAsync(response, HttpStatusCode.Accepted))["runId"]!.GetValue<Guid>();

    private static async Task<JsonArray> ListAsync(WorkingNode node, string path) => (await OkAsync(await node.Client.GetAsync(path))).AsArray();

    private static async Task<JsonNode> ReadAsync(HttpClient http, Guid run) => await OkAsync(await http.GetAsync($"/api/client/runs/{run}"));

    // AC1
    [Fact]
    public async Task No_token_can_start_a_workflow_until_the_owner_chooses_it()
    {
        await using var node = await WorkingNode.StartAsync(accepting: false);
        var workflow = await SaveAsync(node, Definition(Card(1)));
        var (http, id) = await ClientAsync(node);

        Assert.Empty((await OkAsync(await http.GetAsync("/api/client/workflows"))).AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await StartAsync(http, workflow)).StatusCode);
        Assert.Empty((await ListAsync(node, "/api/client-tokens")).Single()!["workflows"]!.AsArray());

        var unknown = await node.Client.PatchAsJsonAsync($"/api/client-tokens/{id}", new { workflows = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        await AllowAsync(node, id, workflow);
        var allowed = Assert.Single((await OkAsync(await http.GetAsync("/api/client/workflows"))).AsArray())!;
        Assert.Equal(workflow, allowed["id"]!.GetValue<Guid>());
        Assert.Equal("Invoice export", allowed["title"]!.GetValue<string>());

        // The choice stays when the owner edits the workflow.
        await node.PostAsync("/api/workflows/templates", new { id = workflow, definition = Definition(Card(1), Card(2, 1)), revision = 1 });
        var run = await RunOfAsync(await StartAsync(http, workflow));
        Assert.Equal(2, (await ReadAsync(http, run))["steps"]!.AsArray().Count);
    }

    // AC2
    [Fact]
    public async Task A_client_gives_values_for_the_parameters_and_a_wrong_one_starts_nothing()
    {
        await using var node = await WorkingNode.StartAsync(accepting: false);
        var workflow = await SaveAsync(node, Gallery());
        var (http, _) = await ClientAsync(node, workflows: workflow);

        var parameters = (await OkAsync(await http.GetAsync("/api/client/workflows"))).AsArray().Single()!["parameters"]!.AsArray();
        Assert.Equal(["client:True", "style:False", "2.album:True"], parameters.Select(p => $"{p!["name"]}:{p["required"]!.GetValue<bool>()}"));

        foreach (var (body, field) in new (object, string)[]
        {
            (new { }, "parameters.client"),
            (new { parameters = new Dictionary<string, object> { ["client"] = "Harbour", ["2.album"] = "Boats", ["colour"] = "red" } }, "parameters.colour"),
            (new { parameters = new Dictionary<string, object> { ["client"] = " ", ["2.album"] = "Boats" } }, "parameters.client"),
            (new { parameters = new Dictionary<string, object> { ["client"] = 3, ["2.album"] = "Boats" } }, "parameters.client"),
            (new { prompt = "Do something else" }, "prompt"),
        })
        {
            var problem = await OkAsync(await StartAsync(http, workflow, body), HttpStatusCode.BadRequest);
            Assert.NotNull(problem["errors"]![field]);
        }
        Assert.Empty(await ListAsync(node, "/api/workflows"));

        var run = await RunOfAsync(await StartAsync(http, workflow,
            new { parameters = new Dictionary<string, string> { ["client"] = "Harbour", ["2.album"] = "Boats" } }));
        Assert.Equal("Prepare the gallery for Harbour in black and white.", (await node.JobAsync(run, 1)).Draft.Prompt);
        Assert.Equal("Tag the album Boats.", (await node.JobAsync(run, 2)).Draft.Prompt);
    }

    // AC3
    [Fact]
    public async Task The_same_key_gives_the_same_run_also_after_a_restart_and_a_day()
    {
        var data = TestNode.NewDataDirectory();
        var node = await WorkingNode.StartAsync(data, accepting: false);
        var workflow = await SaveAsync(node, Definition(Card(1)));
        var other = await SaveAsync(node, Definition(Card(1)));
        var (http, _) = await ClientAsync(node, workflows: [workflow, other]);
        var authorization = http.DefaultRequestHeaders.Authorization;

        var both = await Task.WhenAll(StartAsync(http, workflow, key: "session-42"), StartAsync(http, workflow, key: "session-42"));
        var run = await RunOfAsync(both[0]);
        Assert.Equal(run, await RunOfAsync(both[1]));
        Assert.Single(both, r => r.Headers.Contains("Idempotency-Replayed"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await StartAsync(http, other, key: "session-42")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await StartAsync(http, workflow, key: "not a key")).StatusCode);

        await node.DisposeAsync();
        await using var restarted = await WorkingNode.StartAsync(data, accepting: false);
        restarted.Time.Advance(TimeSpan.FromDays(3));
        var again = restarted.Node.CreateClient();
        again.DefaultRequestHeaders.Authorization = authorization;
        Assert.Equal(run, await RunOfAsync(await StartAsync(again, workflow, key: "session-42")));
        Assert.Single(await ListAsync(restarted, "/api/workflows"));
    }

    // AC4
    [Fact]
    public async Task A_client_follows_its_run_and_gets_a_signed_callback()
    {
        await using var receiver = await CallbackReceiver.StartAsync();
        await using var node = await WorkingNode.StartAsync();
        var workflow = await SaveAsync(node, Definition(Card(1), Card(2, 1)));
        var (http, _) = await ClientAsync(node, workflows: workflow);

        var bad = await OkAsync(await StartAsync(http, workflow, new { callback = new { url = "https://example.com/hook", secret = Secret } }), HttpStatusCode.BadRequest);
        Assert.Equal("callback-url-not-local", bad["code"]!.GetValue<string>());

        var run = await RunOfAsync(await StartAsync(http, workflow, new { callback = new { url = receiver.Url(), secret = Secret } }));
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/client/runs/{run}/events");
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType!.MediaType);
        using var stream = new SseReader(await response.Content.ReadAsStreamAsync());

        await node.EventuallyAsync(() => receiver.Requests.Count == 1);
        Assert.True(receiver.Requests.TryDequeue(out var sent));
        Assert.True(CallbackReceiver.Verifies(sent.Header("Tutti-Signature"), sent.Body, Secret));
        var body = JsonNode.Parse(sent.Body)!;
        Assert.Equal("run.succeeded", body["type"]!.GetValue<string>());
        Assert.Equal(run, body["runId"]!.GetValue<Guid>());

        var last = "";
        while (true)
        {
            var (name, data) = await stream.NextAsync(timeoutMs: 15_000);
            if (name == "end") break;
            if (name == "status") last = JsonNode.Parse(data)!["status"]!.GetValue<string>();
        }
        Assert.Equal("Succeeded", last);
        var view = await ReadAsync(http, run);
        Assert.True(view["finished"]!.GetValue<bool>());
        Assert.Equal("sent", view["callback"]!["state"]!.GetValue<string>());
        Assert.DoesNotContain(Secret, view.ToJsonString());
    }

    // AC4: a receiver that is down is tried again, and a resumed run calls back once more.
    [Fact]
    public async Task A_callback_is_tried_again_and_sent_again_after_a_resume()
    {
        await using var receiver = await CallbackReceiver.StartAsync();
        var refuse = true;
        receiver.Answer = context => { context.Response.StatusCode = refuse ? 503 : 200; return Task.CompletedTask; };
        await using var node = await WorkingNode.StartAsync();
        node.Agent.Script = Answers("TUTTI_FAILED\nNo photos.");
        var workflow = await SaveAsync(node, Definition(Card(1)));
        var (http, _) = await ClientAsync(node, workflows: workflow);
        var run = await RunOfAsync(await StartAsync(http, workflow, new { callback = new { url = receiver.Url(), secret = Secret } }));

        await node.EventuallyAsync(() => receiver.Requests.Count >= 1);
        refuse = false;
        await node.EventuallyAsync(() => receiver.Requests.Count >= 2, TimeSpan.FromSeconds(5));
        var requests = receiver.Requests.ToArray();
        Assert.Equal("run.failed", JsonNode.Parse(requests[0].Body)!["type"]!.GetValue<string>());
        Assert.Equal(requests[0].Header("Tutti-Delivery"), requests[1].Header("Tutti-Delivery"));

        await node.EventuallyAsync(async () => (await ReadAsync(http, run))["callback"]!["state"]!.GetValue<string>() == "sent");
        node.Agent.Script = Answers("TUTTI_OK\ndone");
        await node.PostAsync($"/api/workflows/{run}/resume");
        await node.EventuallyAsync(() => receiver.Requests.Count == 3);
        Assert.Equal("run.succeeded", JsonNode.Parse(receiver.Requests.Last().Body)!["type"]!.GetValue<string>());
        Assert.NotEqual(requests[0].Header("Tutti-Delivery"), receiver.Requests.Last().Header("Tutti-Delivery"));
    }

    // AC5
    [Fact]
    public async Task A_client_reaches_only_its_own_runs_and_nothing_else_about_workflows()
    {
        await using var node = await WorkingNode.StartAsync(accepting: false);
        var pause = new JsonObject { ["id"] = 1, ["title"] = "Check", ["kind"] = "pause", ["prompt"] = "Look at the photos.", ["x"] = 0, ["y"] = 0, ["after"] = new JsonArray() };
        var workflow = await SaveAsync(node, Definition(pause, Card(2, 1)));
        var (http, _) = await ClientAsync(node, workflows: workflow);
        var (stranger, _) = await ClientAsync(node, "Other app", workflow);
        var mine = await RunOfAsync(await StartAsync(http, workflow));
        var owners = await node.RunAsync(Card(1));

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/client/runs/{mine}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/client/runs/{mine}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/client/runs/{owners}")).StatusCode);
        foreach (var path in new[] { "/api/workflows", $"/api/workflows/{mine}", "/api/workflows/templates", $"/api/workflows/templates/{workflow}" })
            Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync(path)).StatusCode);
        foreach (var path in new[] { $"/api/workflows/{mine}/pauses/1/continue", $"/api/workflows/{mine}/stop", $"/api/workflows/{mine}/resume", "/api/workflows/templates" })
            Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync(path, new { })).StatusCode);

        var view = await ReadAsync(http, mine);
        Assert.Equal("Paused", view["status"]!.GetValue<string>());
        Assert.DoesNotContain("Look at the photos", view.ToJsonString());
        Assert.DoesNotContain("Step 2.", view.ToJsonString());
    }

    // AC7, AC8
    [Fact]
    public async Task Revoking_stops_new_starts_and_started_runs_go_on_and_name_their_client()
    {
        await using var node = await WorkingNode.StartAsync(accepting: false);
        var workflow = await SaveAsync(node, Definition(Card(1)));
        var (http, id) = await ClientAsync(node, workflows: workflow);
        var run = await RunOfAsync(await StartAsync(http, workflow));

        await AllowAsync(node, id);
        Assert.Equal(HttpStatusCode.NotFound, (await StartAsync(http, workflow)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/client/runs/{run}")).StatusCode);

        await AllowAsync(node, id, workflow);
        Assert.True((await node.Client.DeleteAsync($"/api/client-tokens/{id}")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await StartAsync(http, workflow)).StatusCode);
        Assert.False(node.Node.Services.GetRequiredService<ClientTokenStore>().Get(id)!.AllowedOrigins.Any());

        await node.SetAsync(new { accepting = true });
        await node.UntilAsync(run, "Succeeded");
        var detail = await node.GetAsync($"/api/workflows/{run}");
        Assert.Equal("Studio app", detail["client"]!["name"]!.GetValue<string>());
        Assert.Null((await node.GetAsync($"/api/workflows/{await node.RunAsync(Card(1))}"))["client"]);
    }

    // AC8: a client that starts a failed workflow again is not the owner stepping in.
    [Fact]
    public async Task Starting_again_from_a_client_is_not_an_intervention()
    {
        await using var node = await WorkingNode.StartAsync();
        node.Agent.Script = Answers("TUTTI_FAILED\nNo photos.");
        var workflow = await SaveAsync(node, Definition(Card(1)));
        var (http, _) = await ClientAsync(node, workflows: workflow);
        var run = await RunOfAsync(await StartAsync(http, workflow));
        await node.UntilAsync(run, "Failed");
        await RunOfAsync(await StartAsync(http, workflow));
        Assert.Equal(0, (await node.GetAsync($"/api/workflows/{run}/score"))["interventions"]!.GetValue<int>());
    }
}

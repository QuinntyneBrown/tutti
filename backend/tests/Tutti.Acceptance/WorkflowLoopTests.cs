// Traces to: L2-092
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string Loops = Url + "/loops";

    private static JsonObject Loop(int id, string scope = "branch", params int[] after)
    {
        var card = Card(id, after);
        card["loop"] = new JsonObject { ["interval"] = "every minute", ["seconds"] = 60, ["scope"] = scope };
        return card;
    }

    private static void Succeed(TestNode node, Guid id, JsonElement? output = null)
    {
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded, ExitCode = 0, Output = output });
    }

    [Theory]
    [InlineData("branch", 3)]
    [InlineData("prompt", 1)]
    [InlineData("workflow", 5)]
    public async Task Loop_repeats_the_selected_cards_with_the_right_prerequisites(string scope, int expectedCount)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var body = Request(Card(5, 3), Card(1), Loop(2, scope, 1), Card(3, 2, 4), Card(4));
        var initial = await Start(owner, body);
        var id = initial["id"]!.GetValue<Guid>();
        var start = time.GetUtcNow();
        Assert.Equal(start.AddMinutes(1).ToUnixTimeMilliseconds(), initial["schedule"]!["nextAt"]!.GetValue<DateTimeOffset>().ToUnixTimeMilliseconds());
        Assert.Equal(5, initial["jobs"]!.AsArray().Count);
        await Start(owner, body);
        Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Loops))!);
        foreach (var job in initial["jobs"]!.AsArray()) Succeed(node, job!["jobId"]!.GetValue<Guid>());
        Assert.Equal("Succeeded", runs.Get(id)!.Status);
        time.Advance(TimeSpan.FromSeconds(59));
        Assert.Single(runs.Recent());
        time.Advance(TimeSpan.FromSeconds(2));
        await TestNode.Eventually(() => runs.Recent().Count == 2, time);
        var next = runs.Get(runs.Recent().First().Id)!;
        Assert.NotEqual(id, next.Id);
        Assert.Equal(expectedCount, next.Jobs.Length);
        Guid Job(int cardId) => next.Jobs.Single(j => j.CardId == cardId).JobId;
        Assert.NotEqual(JobId(initial, 2), Job(2));
        Assert.Equal([scope == "workflow" ? Job(1) : JobId(initial, 1)], ledger.GetJob(Job(2))!.Draft.DependsOn);
        if (scope != "prompt")
        {
            Assert.Equal([Job(2), scope == "workflow" ? Job(4) : JobId(initial, 4)], ledger.GetJob(Job(3))!.Draft.DependsOn);
            Assert.Equal([Job(3)], ledger.GetJob(Job(5))!.Draft.DependsOn);
        }
        Assert.All(next.Definition.Cards, c => Assert.All(c.After, pre => Assert.Contains(next.Jobs, j => j.CardId == pre)));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"{Loops}/{id}/stop", null)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Loops))!);
        Assert.True(ledger.GetJob(Job(2))!.Status.IsActive());
        foreach (var job in next.Jobs) Succeed(node, job.JobId);
        time.Advance(TimeSpan.FromHours(2));
        Assert.Equal(2, runs.Recent().Count);
        var detail = await owner.GetFromJsonAsync<JsonObject>($"{Url}/{next.Id}");
        Assert.True(detail!["schedule"]!["stopped"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Loop_skips_busy_ticks_and_coalesces_elapsed_intervals_after_restart()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-loop-");
        try
        {
            Guid id;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var request = Request(Loop(1));
                var template = request.DeepClone();
                template["revision"] = 0;
                (await owner.PostAsJsonAsync(Templates, template)).EnsureSuccessStatusCode();
                Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Loops))!);
                var first = await Start(owner, request);
                id = first["id"]!.GetValue<Guid>();
                var time = node.Services.GetRequiredService<FakeTimeProvider>();
                time.Advance(TimeSpan.FromMinutes(3));
                var deadline = time.GetUtcNow();
                var runs = node.Services.GetRequiredService<WorkflowStore>();
                await TestNode.Eventually(() =>
                    runs.Get(id)!.Schedule!.NextAt > deadline, time);
                Assert.Single(runs.Recent());
                Succeed(node, JobId(first, 1));
            }
            await using (var next = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var clock = next.Services.GetRequiredService<FakeTimeProvider>();
                var owner = await next.CreateSessionClientAsync();
                clock.Advance(TimeSpan.FromHours(2));
                var runs = next.Services.GetRequiredService<WorkflowStore>();
                await TestNode.Eventually(() => runs.Recent().Count == 2, clock);
                var active = (await owner.GetFromJsonAsync<JsonArray>(Loops))!;
                var schedule = Assert.Single(active)!;
                Assert.True(schedule["nextAt"]!.GetValue<DateTimeOffset>() > clock.GetUtcNow());
                Assert.Equal(runs.Recent()[0].Id, schedule["lastRunId"]!.GetValue<Guid>());
                (await owner.PostAsync($"{Loops}/{id}/stop", null)).EnsureSuccessStatusCode();
            }
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Loops))!);
            await Start(client, Request(Loop(1)));
            restarted.Services.GetRequiredService<LedgerStore>().ClearAll();
            Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Loops))!);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Loop_rejects_invalid_schedules_and_protects_stop()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var other = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync(Loops)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"{Loops}/{Guid.NewGuid()}/stop", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"{Loops}/{Guid.NewGuid()}/stop", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, Request(Loop(1), Loop(2)))).StatusCode);
        foreach (var (field, value) in new (string, JsonNode?)[] {
            ("interval", ""), ("interval", new string('a',161)), ("seconds", 59), ("seconds", 31536001),
            ("seconds", 60.1), ("scope", "unknown"), ("scope", null)
        })
        {
            var loop = Loop(1);
            loop["loop"]![field] = value;
            var request = Request(loop);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, request)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, request)).StatusCode);
        }
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Loops))!);
    }
}

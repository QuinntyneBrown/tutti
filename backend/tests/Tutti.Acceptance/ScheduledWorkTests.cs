// Traces to: L2-099
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Testing;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string Schedules = "/api/schedules";
    private static readonly object Report = new { kind = "review", title = "Report", prompt = "Private prompt" };

    private static async Task<JsonNode> Schedule(HttpClient owner, object body)
    {
        var response = await owner.PostAsJsonAsync(Schedules, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonObject>();
        Assert.DoesNotContain("Private prompt", result!.ToJsonString());
        return result;
    }

    [Fact]
    public async Task ScheduledWork_once_waits_until_due_then_runs_the_graph_once()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var definition = Request(Card(1), Card(2, 1))["definition"]!;
        definition["parameters"] = new JsonArray(new JsonObject { ["name"] = "topic" });
        definition["cards"]![0]!["prompt"] = "Check {{topic}}";
        await Schedule(owner, new { startAt = clock.GetUtcNow().AddMinutes(1), definition,
            values = new[] { new { name = "topic", value = "Private prompt" } } });
        clock.Advance(TimeSpan.FromSeconds(59));
        service.Tick();
        Assert.Empty(runs.Recent());
        clock.Advance(TimeSpan.FromSeconds(1));
        service.Tick();
        service.Tick();
        var run = runs.Get(Assert.Single(runs.Recent()).Id)!;
        Assert.Equal("Check Private prompt", run.Definition.Cards[0].Prompt);
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal([run.Jobs[0].JobId], ledger.GetJob(run.Jobs[1].JobId)!.Draft.DependsOn);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
    }

    [Fact]
    public async Task ScheduledWork_hourly_coalesces_skips_busy_and_stops()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var startAt = clock.GetUtcNow().AddHours(1);
        var entry = await Schedule(owner, new { startAt, everySeconds = 3600, job = Report });
        async Task<JsonNode> Current() => Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Schedules))!)!;
        clock.Advance(TimeSpan.FromMinutes(185));
        service.Tick();
        var first = (await Current())["lastId"]!.GetValue<Guid>();
        Assert.Equal(startAt.AddHours(3), (await Current())["nextAt"]!.GetValue<DateTimeOffset>());
        clock.Advance(TimeSpan.FromHours(1));
        service.Tick();
        Assert.Equal(first, (await Current())["lastId"]!.GetValue<Guid>());
        Succeed(node, first);
        clock.Advance(TimeSpan.FromHours(1));
        service.Tick();
        var second = (await Current())["lastId"]!.GetValue<Guid>();
        Assert.NotEqual(first, second);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"{Schedules}/{entry["id"]}")).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
        Assert.True(node.Services.GetRequiredService<LedgerStore>().GetJob(second)!.Status.IsActive());
        Assert.Equal(2, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
    }

    [Fact]
    public async Task ScheduledWork_rejects_invalid_requests_and_anonymous_access()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var startAt = node.Services.GetRequiredService<FakeTimeProvider>().GetUtcNow().AddDays(1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync(Schedules)).StatusCode);
        foreach (var invalid in new object[] {
            new { startAt, job = Report, everySeconds = 59 },
            new { startAt, job = Report, everySeconds = 3600, weeklyZone = "UTC" },
            new { startAt, job = Report, weeklyZone = "invalid/zone" },
            new { startAt, definition = Request(Loop(1))["definition"] },
            new { startAt, job = Report, definition = Request(Card(1))["definition"] },
            new { startAt = "2027-12-25", job = Report },
            new { startAt = startAt.AddDays(-2), job = Report },
            new { startAt, job = new { prompt = "missing title" } } })
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Schedules, invalid)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
    }

    [Fact]
    public async Task ScheduledWork_Mondays_survive_restart_and_spring_forward()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-schedule-");
        try
        {
            var startAt = DateTimeOffset.Parse("2040-03-05T09:00:00-05:00");
            TestNode Open()
            {
                var time = new FakeTimeProvider(startAt.ToUniversalTime().AddSeconds(-10));
                return TestNode.WithData(dir.FullName).OnNetwork(new SimulatedNetwork(time, seed: 1), time, "owner").JoinFactory(Factory);
            }
            await using (var node = Open())
            {
                var owner = await node.CreateSessionClientAsync();
                await Schedule(owner, new { startAt, weeklyZone = "America/Toronto",
                    definition = Request(Card(1))["definition"] });
            }
            await using var next = Open();
            var client = await next.CreateSessionClientAsync();
            var clock = next.Services.GetRequiredService<FakeTimeProvider>();
            clock.SetUtcNow(startAt.ToUniversalTime());
            var runs = next.Services.GetRequiredService<WorkflowStore>();
            await TestNode.Eventually(() => runs.Recent().Count == 1, clock);
            var entry = Assert.Single((await client.GetFromJsonAsync<JsonArray>(Schedules))!)!;
            Assert.Equal(startAt.AddDays(7).AddHours(-1), entry["nextAt"]!.GetValue<DateTimeOffset>());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task ScheduledWork_Christmas_job_runs_once_and_factory_reset_removes_pending_work()
    {
        var startAt = DateTimeOffset.Parse("2040-12-25T09:00:00-05:00");
        var clock = new FakeTimeProvider(startAt.ToUniversalTime().AddMinutes(-1));
        await using var node = new TestNode().OnNetwork(new SimulatedNetwork(clock, seed: 1), clock, "owner").JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var entry = await Schedule(owner, new { startAt, job = Report });
        Assert.Equal(startAt, entry["nextAt"]!.GetValue<DateTimeOffset>());
        service.Tick();
        Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        clock.Advance(TimeSpan.FromMinutes(1));
        service.Tick();
        service.Tick();
        Assert.Single((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
        await Schedule(owner, new { startAt = startAt.AddDays(1), job = Report });
        node.Services.GetRequiredService<LedgerStore>().ClearAll();
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
    }

    [Theory]
    [InlineData("2040-03-04T02:30:00-05:00", "2040-03-18T02:30:00-04:00")]
    [InlineData("2040-10-28T01:30:00-04:00", "2040-11-04T01:30:00-04:00")]
    public void ScheduledWork_weekly_handles_missing_and_ambiguous_wall_times(string first, string expected)
    {
        var request = new ScheduleRequest(first, WeeklyZone: "America/Toronto");
        Assert.Equal(DateTimeOffset.Parse(expected), request.Next(request.Start()));
    }
}

// Traces to: L2-315, L2-099
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed class JobTemplateScheduleTests
{
    private const string Schedules = "/api/schedules";
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Scheduled Job Template Factory", new byte[32]);

    private static JsonObject TemplateDef(string title = "Weekly audit", string prompt = "Audit {{service}} in {{region}}") => new()
    {
        ["title"] = title,
        ["prompt"] = prompt,
        ["priority"] = "high",
        ["modelTier"] = "balanced",
        ["parameters"] = new JsonArray(
            new JsonObject { ["name"] = "service" },
            new JsonObject { ["name"] = "region", ["defaultValue"] = "us-east" }),
    };

    private static void Succeed(TestNode node, Guid id)
    {
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded, ExitCode = 0 });
    }

    [Fact]
    public async Task Scheduled_templated_job_once_waits_then_launches_with_resolved_prompt_and_omits_secrets()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();

        var response = await owner.PostAsJsonAsync(Schedules, new
        {
            startAt = clock.GetUtcNow().AddMinutes(2),
            jobTemplate = TemplateDef(),
            values = new[] { new { name = "service", value = "Private billing secret" } },
            templateId = Guid.NewGuid(),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var summary = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("job", summary["kind"]!.GetValue<string>());
        Assert.Equal("Weekly audit", summary["title"]!.GetValue<string>());
        Assert.DoesNotContain("Private billing secret", summary.ToJsonString());
        Assert.DoesNotContain("Audit", summary.ToJsonString());

        clock.Advance(TimeSpan.FromSeconds(119));
        service.Tick();
        Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());

        clock.Advance(TimeSpan.FromSeconds(1));
        service.Tick();
        service.Tick();

        var jobs = (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray();
        var jobId = Assert.Single(jobs)!["jobId"]!.GetValue<Guid>();
        var job = store.GetJob(jobId)!;
        Assert.Equal("Audit Private billing secret in us-east", job.Draft.Prompt);
        Assert.Equal("balanced", job.Draft.ModelTier);
        Assert.StartsWith("scheduled:", job.Draft.DedupKey);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
    }

    [Fact]
    public async Task Scheduled_templated_job_hourly_coalesces_skips_active_stops_and_clears_on_leave()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var startAt = clock.GetUtcNow().AddHours(1);

        var created = await owner.PostAsJsonAsync(Schedules, new
        {
            startAt,
            everySeconds = 3600,
            jobTemplate = TemplateDef(),
            values = new[] { new { name = "service", value = "api" } },
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<Guid>();

        async Task<JsonNode> Current() => Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Schedules))!)!;

        // Miss 3 ticks during downtime: launches once, keeps cadence.
        clock.Advance(TimeSpan.FromMinutes(185));
        service.Tick();
        var first = (await Current())["lastId"]!.GetValue<Guid>();
        Assert.Equal(startAt.AddHours(3), (await Current())["nextAt"]!.GetValue<DateTimeOffset>());

        // Active job skips next tick.
        clock.Advance(TimeSpan.FromHours(1));
        service.Tick();
        Assert.Equal(first, (await Current())["lastId"]!.GetValue<Guid>());

        Succeed(node, first);
        clock.Advance(TimeSpan.FromHours(1));
        service.Tick();
        var second = (await Current())["lastId"]!.GetValue<Guid>();
        Assert.NotEqual(first, second);

        // Stop removes schedule without cancelling running job.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"{Schedules}/{id}")).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
        Assert.True(store.GetJob(second)!.Status.IsActive());

        // Leaving factory clears schedules.
        await owner.PostAsJsonAsync(Schedules, new
        {
            startAt = clock.GetUtcNow().AddHours(1),
            weeklyZone = "America/Toronto",
            jobTemplate = TemplateDef(),
            values = new[] { new { name = "service", value = "auth" } },
        });
        store.ClearAll();
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
    }

    [Fact]
    public async Task Scheduled_templated_job_rejects_conflicting_and_invalid_payloads()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var startAt = node.Services.GetRequiredService<FakeTimeProvider>().GetUtcNow().AddDays(1);
        var plainJob = new { title = "Plain", prompt = "Do work" };
        var wfDef = new
        {
            title = "WF",
            cards = new[] { new { id = 1, x = 40, y = 60, title = "One", prompt = "Do", after = Array.Empty<int>() } },
        };

        foreach (var invalid in new object[]
        {
            new { startAt, job = plainJob, jobTemplate = TemplateDef() },
            new { startAt, definition = wfDef, jobTemplate = TemplateDef() },
            new { startAt, job = plainJob, values = new[] { new { name = "service", value = "api" } } },
            new { startAt, jobTemplate = TemplateDef() }, // missing required 'service'
            new { startAt, jobTemplate = new { title = "Bad", prompt = "Do", requiredCapabilities = new[] { "sign-in:app" } } },
            new { startAt, jobTemplate = TemplateDef(), everySeconds = 59 },
            new { startAt, jobTemplate = TemplateDef(), weeklyZone = "invalid/zone" },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Schedules, invalid)).StatusCode);
        }
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);
    }
}

// Traces to: L2-329
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Jobs;
using Tutti.Node.Scheduling;
using Tutti.Node.Api;

namespace Tutti.Acceptance;

public class Planning418Tests
{
    [Fact]
    public async Task Forecast_never_dispatches_or_overlaps_jobs()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var pc = Guid.NewGuid();
        var id = Guid.NewGuid();
        store.Append(new JobCreated { Origin = pc, JobId = id, Sequence = 1, Timestamp = 1, Draft = new JobDraft { Title = "Test", Prompt = "secret", RequiredCapabilities = ["missing:cap"] } });
        var count = store.CountEvents();
        var plan = await client.GetFromJsonAsync<JsonElement>("/api/gantt/forecast?minutes=60");
        Assert.DoesNotContain("secret", plan.ToString());
        Assert.Equal(id, plan.GetProperty("blocked")[0].GetProperty("jobId").GetGuid());
        Assert.Equal(count, store.CountEvents());

        using var scope = node.Services.CreateScope();
        var planner = scope.ServiceProvider.GetRequiredService<QueueForecast>();
        var now = DateTimeOffset.UtcNow;
        WorkerView worker = new(pc, "Studio", true, "online", true, 1, ["agent:test"], now, null, false, false) { Slots = 1 };
        JobState Job(string title, JobPriority priority, params Guid[] after) => new()
        {
            JobId = Guid.NewGuid(), Status = JobStatus.Queued,
            Draft = new JobDraft { Title = title, Priority = priority, DependsOn = after }
        };
        var first = Job("A", JobPriority.High);
        var ordered = planner.Simulate(now, now.AddDays(1), [worker],
            [Job("B", JobPriority.High, first.JobId), Job("C", JobPriority.Normal), first]);
        Assert.Equal(["A","B","C"], ordered.Attempts.Select(a => a.Title));
        Assert.Equal(ordered.Attempts[0].End, ordered.Attempts[1].Start);
        Assert.Equal(ordered.Attempts[1].End, ordered.Attempts[2].Start);
    }
}

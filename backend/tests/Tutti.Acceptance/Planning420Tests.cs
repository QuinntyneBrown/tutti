// Traces to: L2-331
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Jobs;
using Tutti.Node.Scheduling;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public class Planning420Tests
{
    [Fact]
    public async Task Empty_queue_reports_the_whole_week_as_unfilled()
    {
        await using var node = new TestNode();
        var result = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/gantt/forecast?minutes=10080");
        Assert.Equal(0, result.GetProperty("summary").GetProperty("busy").GetDouble());
        var now = DateTimeOffset.UtcNow;
        var id = Guid.NewGuid();
        var plan = new Forecast(now, now.AddDays(7), [new(id,"Mac",8,8,"ready")], [], [], 0, false);
        Assert.Equal(1344, plan.Summary.Needed);
        Assert.Equal(now, plan.Summary.FirstGap);
        for (int i = 1; i <= 8; i++)
            plan.Attempts.Add(new(Guid.NewGuid(), "job", id, "Mac", i, now, now.AddDays(8), "Estimated",
                new(1,1,1,"step","low"), false));
        Assert.Equal(100d, plan.Summary.Percent);
        Assert.Null(plan.Summary.FirstGap);
        Assert.Equal(0, plan.Summary.Needed);
        Assert.Null((plan with { Deferred = 1 }).Summary.QueueEnd);
    }
}

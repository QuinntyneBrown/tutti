// Traces to: L2-330
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Jobs;
using Tutti.Node.Scheduling;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public class Planning419Tests
{
    [Fact]
    public async Task Forecast_projects_nested_work_without_advancing_the_schedule()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        node.Services.GetRequiredService<Tutti.Node.Factory.CurrentFactory>().Set(new(Guid.NewGuid(),"Studio",new byte[32]));
        var schedules = node.Services.GetRequiredService<WorkSchedules>();
        var start = node.Services.GetRequiredService<TimeProvider>().GetUtcNow().AddMinutes(10);
        WorkflowDefinition child = new("Nested", [new(1,0,0,"Compile","build",[])]);
        WorkflowDefinition graph = new("Release", [new(1,0,0,"Phase","",[],"workflow",Workflow:child),new(2,0,0,"Test","check",[1])]);
        var scheduled = schedules.Create(new ScheduleRequest(start.ToString("O"), EverySeconds:7200, Definition:graph));
        var plan = await client.GetFromJsonAsync<JsonElement>("/api/gantt/forecast?minutes=90");
        Assert.Contains("Release", plan.ToString());
        using var scope = node.Services.CreateScope();
        var projection = scope.ServiceProvider.GetRequiredService<WorkflowProjection>();
        var until = start.AddHours(3);
        projection.Prepare(start, until, []);
        var batch = projection.Release(start, until, []);
        Assert.Equal(2, batch.Count);
        Assert.Equal(batch[0].JobId, Assert.Single(batch[1].Draft.DependsOn));
        Assert.Empty(projection.Release(start.AddHours(2), until, [])); // previous run still active
        Assert.Equal(scheduled.NextAt, schedules.List().Single().NextAt);
        Assert.Equal(0,node.Services.GetRequiredService<LedgerStore>().CountEvents());
    }
}

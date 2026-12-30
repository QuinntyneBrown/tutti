// Traces to: L2-328
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Jobs;
using Tutti.Node.Scheduling;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public class Planning417Tests
{
    [Fact]
    public async Task Estimate_uses_successful_samples_and_configured_fallback()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var pc = Guid.NewGuid();
        var draft = new JobDraft { Title = "Build", Prompt = "p" };
        long sequence = 0;
        Guid Seed(int minutes)
        {
            var id = Guid.NewGuid();
            void Add(LedgerEvent e, int minute = 0) => store.Append(e with
            {
                JobId = id, Origin = pc, Sequence = ++sequence, Timestamp = HybridTimestamp.Pack(100000 + minute * 60000, (int)sequence)
            });
            Add(new JobCreated { Draft = draft });
            if (minutes > 0)
            {
                Add(new JobClaimed { Node = pc });
                Add(new JobStarted { Node = pc });
                Add(new JobCompleted { Node = pc, Outcome = JobOutcome.Succeeded }, minutes);
            }
            return id;
        }
        var waiting = Seed(0);
        async Task<JsonElement> Estimate() => await client.GetFromJsonAsync<JsonElement>($"/api/gantt/estimate/{waiting}?node={pc}");
        Assert.Equal("default", (await Estimate()).GetProperty("source").GetString());
        Seed(10);
        Seed(20);
        var estimate = await Estimate();
        Assert.Equal(900, estimate.GetProperty("seconds").GetDouble());
        Assert.Equal(2, estimate.GetProperty("samples").GetInt32());
    }
}

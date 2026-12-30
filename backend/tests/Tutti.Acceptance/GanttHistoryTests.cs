// Traces to: L2-326
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public class GanttHistoryTests
{
    [Fact]
    public async Task Window_selects_started_attempts_and_preserves_actual_times()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var id = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var start = DateTimeOffset.Parse("2025-01-01T00:00:00Z");
        void Add(int hour, LedgerEvent e) => store.Append(e with
        {
            Origin = a, Sequence = hour + 1, Timestamp = HybridTimestamp.Pack(start.AddHours(hour).ToUnixTimeMilliseconds(), 0), JobId = id
        });
        Add(0, new JobCreated { Draft = new JobDraft { Title = "Build", Prompt = "private" } });
        Add(1, new JobClaimed { Node = a });
        Add(2, new JobStarted { Node = a });
        Add(3, new JobRequeued { Node = a });
        Add(4, new JobClaimed { Node = b });
        Add(5, new JobStarted { Node = b });
        string Url(int left, int right) => $"/api/gantt?from=2025-01-01T{left:00}:00Z&to=2025-01-01T{right:00}:00Z";
        async Task<JsonElement> Read(int left, int right) => await client.GetFromJsonAsync<JsonElement>(Url(left, right));
        var result = await Read(1, 6);
        Assert.DoesNotContain("private", result.ToString());
        var attempts = result.GetProperty("attempts");
        Assert.Equal(2, attempts.GetArrayLength());
        Assert.Equal(start.AddHours(2), attempts[0].GetProperty("start").GetDateTimeOffset());
        Assert.Equal("Requeued", attempts[0].GetProperty("status").GetString());
        Assert.Equal(b, attempts[1].GetProperty("node").GetGuid());
        Assert.Equal("Running", attempts[1].GetProperty("status").GetString());
        Assert.Equal(0, (await Read(3, 5)).GetProperty("attempts").GetArrayLength());
        Add(8, new JobCancelled());
        Assert.True(store.Compact(id));
        var snapshot = await Read(6, 7);
        Assert.True(snapshot.GetProperty("incomplete").GetBoolean());
        Assert.Equal(start.AddHours(8), snapshot.GetProperty("attempts")[0].GetProperty("end").GetDateTimeOffset());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Url(8, 6))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/gantt")).StatusCode);
    }
}

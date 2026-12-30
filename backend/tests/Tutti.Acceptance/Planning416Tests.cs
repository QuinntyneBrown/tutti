// Traces to: L2-327
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Storage;
using Tutti.Node.Factory;
using Tutti.Node.Scheduling;

namespace Tutti.Acceptance;

public class Planning416Tests
{
    [Fact]
    public async Task Only_observed_intervals_contribute_capacity()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var result = await client.GetFromJsonAsync<JsonElement>("/api/gantt?from=2025-01-01T00:00Z&to=2025-01-01T01:00Z");
        Assert.True(result.GetProperty("capacity").GetProperty("partial").GetBoolean());
        var factory = Guid.NewGuid();
        node.Services.GetRequiredService<CurrentFactory>().Set(new(factory, "Test", new byte[32]));
        using var db = node.Services.GetRequiredService<NodeDatabase>().Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO slot_history VALUES ($factory,$id,'Mac',0,7200000,2,1,0)";
        cmd.Parameters.AddWithValue("$factory", factory.ToString());
        cmd.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
        cmd.ExecuteNonQuery();
        var history = node.Services.GetRequiredService<CapacityHistory>();
        var usage = history.Read(DateTimeOffset.UnixEpoch.AddMinutes(30), DateTimeOffset.UnixEpoch.AddMinutes(90));
        Assert.False(usage.Partial);
        Assert.Equal(2, usage.Hours);
        Assert.Equal(1, usage.Busy);
        Assert.Equal(50d, usage.Percent);
        Assert.True(history.Read(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddHours(3)).Partial);
    }
}

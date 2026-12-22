// Traces to: L2-239
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Tutti.Acceptance.Support;
using Tutti.Node.Telemetry;

public class TelemetryMachineTests
{
    [Fact]
    public async Task MachineReadingsSeparateUnknownFromZeroAndExcludeKeys()
    {
        var secret = Enumerable.Repeat((byte)171, 32).ToArray();
        var factory = Guid.NewGuid();
        await using var node = new TestNode().JoinFactory(new(factory, "studio", secret));
        var source = node.Services.GetRequiredService<MachineSource>();
        var snapshot = source.Capture();
        JsonElement Read(int id) => JsonSerializer.SerializeToElement(snapshot[id].Data, JsonSerializerOptions.Web);
        Assert.Equal(11, snapshot.Count);
        Assert.False(Read(2).GetProperty("ready").GetBoolean());
        Assert.True(Read(3).GetProperty("pid").GetInt32() > 0);
        Assert.Equal(JsonValueKind.Null, Read(4).GetProperty("processPercent").ValueKind);
        Assert.True(Read(5).GetProperty("workingBytes").GetInt64() > 0);
        Assert.True(Read(6).GetProperty("gen0").GetInt32() >= 0);
        Assert.True(Read(7).GetProperty("availableBytes").GetInt64() > 0);
        Assert.Equal(factory, Read(9).GetProperty("factoryId").GetGuid());
        Assert.Equal(0, Read(10).GetProperty("count").GetInt32());
        Assert.Equal(0, Read(11).GetProperty("rejected").GetInt64());
        Assert.DoesNotContain(Convert.ToBase64String(secret), JsonSerializer.Serialize(snapshot));
        var rows = new Rows(["a","b"]);
        Assert.Equal("a", rows.At(1));
        Assert.Equal("b", rows.At(2));
        Assert.Equal("a", rows.At(3));
    }
}

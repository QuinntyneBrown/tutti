// Traces to: L2-324. Independent owner files.
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Factory;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Acceptance.Support;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ArtifactLibraryTests
{
    private const string Root = "/api/artifacts";

    [Fact]
    public async Task Owner_manages_binary_files_and_immutable_revisions()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();
        var bytes = new byte[] { 0, 255, 7 };
        var created = await owner.PostAsync(Root + "?name=a.bin", new ByteArrayContent(bytes));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var file = await created.Content.ReadFromJsonAsync<JsonElement>();
        var path = Root + "/" + file.GetProperty("id").GetGuid();
        var original = path + "/content?version=" + file.GetProperty("version").GetGuid();
        (await owner.PatchAsJsonAsync(path, new { name = "new.bin", description = "research" })).EnsureSuccessStatusCode();
        Assert.Single((await owner.GetFromJsonAsync<JsonElement>(Root + "?q=research&type=bin")).GetProperty("items").EnumerateArray());
        (await owner.PutAsync(path + "/content", new StringContent("updated"))).EnsureSuccessStatusCode();
        Assert.Equal(bytes, await owner.GetByteArrayAsync(original));
        Assert.Equal("updated", await owner.GetStringAsync(path + "/content"));
        (await owner.DeleteAsync(path)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(original)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync(Root + "?name=../bad", new StringContent("x"))).StatusCode);
    }

    [Fact]
    public async Task Large_content_supports_range_requests_and_split_credentials_are_rejected()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();
        var bytes = new byte[17 * 1024 * 1024];
        bytes[^1] = 74;
        var response = await owner.PostAsync(Root + "?name=large.dat", new ByteArrayContent(bytes));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Get, response.Headers.Location + "/content");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(bytes.Length - 1, null);
        var range = await owner.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, range.StatusCode);
        Assert.Equal(new byte[] { 74 }, await range.Content.ReadAsByteArrayAsync());
        var secret = new string(' ', 65534) + "ghp_" + new string('a', 36);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync(Root + "?name=data.txt", new StringContent(secret))).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_peer_keeps_a_verified_copy_and_observes_deletion(bool disconnect)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(time, seed: 397);
        var factory = new FactoryMembership(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
        await using var a = new TestNode().OnNetwork(network, time, "owner").JoinFactory(factory);
        await using var b = new TestNode().OnNetwork(network, time, "worker").JoinFactory(factory);
        var owner = await a.CreateSessionClientAsync();
        var replica = await b.CreateSessionClientAsync();
        var bytes = RandomNumberGenerator.GetBytes(270123);
        var response = await owner.PostAsync(Root + "?name=data.bin", new ByteArrayContent(bytes));
        var path = response.Headers.Location!.ToString();
        async Task WaitFor(HttpStatusCode expected)
        {
            for (var i = 0; i < 150; i++)
            {
                if ((await replica.GetAsync(path + "/content")).StatusCode == expected) return;
                time.Advance(TimeSpan.FromMilliseconds(200));
                await Task.Delay(5);
            }
            Assert.Fail("Replica did not reach " + expected);
        }
        await WaitFor(HttpStatusCode.OK);
        var link = path.Replace("/api/", "/") + "/content";
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.CreateClient().GetAsync(link)).StatusCode);
        Assert.Equal(bytes, await replica.GetByteArrayAsync(link));
        Assert.Equal(bytes, await owner.GetByteArrayAsync(link));
        if (disconnect)
        {
            await a.KillAsync();
            time.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(bytes, await replica.GetByteArrayAsync(link));
            return;
        }
        (await owner.DeleteAsync(path)).EnsureSuccessStatusCode();
        await WaitFor(HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.NotFound, (await replica.GetAsync(link)).StatusCode);
    }
}

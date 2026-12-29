// Traces to: L2-324. Independent owner files.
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
}

// Traces to: L2-349 AC2–3
using System.Net;
using System.Net.Http.Json;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

public class PromptReaderTests(TestNode node) : IClassFixture<TestNode>
{
    [Fact]
    public async Task Only_the_local_owner_can_read_a_matching_description()
    {
        node.JoinFactory(new(Guid.NewGuid(), "Studio", new byte[32]));
        var folder = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "prompt-explanations"));
        var digest = new string('a', 64);
        var path = "/api/prompt-explanations/" + digest;
        var client = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "x")).StatusCode);

        var text = string.Join(" ", Enumerable.Repeat("test", 50));
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, digest + ".txt"), text);
        Assert.Equal(text, await client.GetFromJsonAsync<string>(path));
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync(path)).StatusCode);
    }
}

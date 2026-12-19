// Traces to: L2-057
using System.Net;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

public class PingTests(TestNode factory) : IClassFixture<TestNode>
{
    // L2-057 (harness smoke test): the in-process node answers its liveness probe.
    [Fact]
    public async Task Ping_returns_200()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/ping");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

// Traces to: L2-057
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class TestSeamsTests(TestNode node) : IClassFixture<TestNode>
{
    // L2-057 AC1: every external dependency resolves to an in-memory fake in tests.
    [Theory]
    [InlineData(typeof(IAgentRunner))]
    [InlineData(typeof(IMeshTransport))]
    [InlineData(typeof(IRealtimeNotifier))]
    [InlineData(typeof(IWorkspaceProvider))]
    [InlineData(typeof(ISecretStore))]
    [InlineData(typeof(IProcessRunner))]
    [InlineData(typeof(IProcessEnvironment))]
    [InlineData(typeof(IDiskSpace))]
    [InlineData(typeof(INetworkInterfaces))]
    [InlineData(typeof(TimeProvider))]
    public void Seams_resolve_to_fakes(Type seam)
    {
        _ = node.Server; // build the host
        var implementation = node.Services.GetRequiredService(seam);

        var assembly = implementation.GetType().Assembly.GetName().Name;
        Assert.Contains(assembly, new[] { "Tutti.Testing", "Microsoft.Extensions.TimeProvider.Testing" });
    }

    // L2-057 AC1: real processes and sockets are blocked in test runs.
    [Fact]
    public void Real_adapters_are_blocked_in_tests()
    {
        Assert.True(RealWorldGuard.Blocked);
        var error = Assert.Throws<InvalidOperationException>(() => RealWorldGuard.Check("an agent process"));
        Assert.Contains("an agent process", error.Message);
    }
}

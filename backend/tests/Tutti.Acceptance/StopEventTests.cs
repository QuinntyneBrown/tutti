// Traces to: L2-041 AC2 (Windows: the tray asks the node to stop through a named event)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class StopEventTests
{
    // On Windows a windowless child process cannot be sent Ctrl+C, so the tray sets a named event and the node runs its
    // graceful stop, exactly as for SIGTERM.
    [Fact]
    public async Task Setting_the_stop_event_runs_the_graceful_stop()
    {
        if (!OperatingSystem.IsWindows()) return; // named events exist only on Windows
        var name = $@"Local\Tutti.Test.{Guid.NewGuid():N}";
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var node = new TestNode().OnNetwork(new SimulatedNetwork(time, seed: 74), time, "a").WithSetting("Tutti:Service:StopEvent", name);
        var lifetime = node.Services.GetRequiredService<IHostApplicationLifetime>();
        await TestNode.Eventually(() => node.Logs.Messages.Any(m => m.Contains("Listening for stop requests")), time);
        Assert.False(lifetime.ApplicationStopping.IsCancellationRequested);

        using (var stop = EventWaitHandle.OpenExisting(name)) stop.Set();

        await TestNode.Eventually(() => lifetime.ApplicationStopping.IsCancellationRequested, time);
        Assert.Contains(node.Logs.Messages, m => m.Contains("Stop requested by the Tutti tray"));
    }

    [Fact]
    public async Task Without_a_stop_event_the_node_does_not_listen()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var node = new TestNode().OnNetwork(new SimulatedNetwork(time, seed: 74), time, "a");
        _ = node.Services.GetRequiredService<IHostApplicationLifetime>();
        time.Advance(TimeSpan.FromSeconds(1));
        await Task.Delay(100);
        Assert.DoesNotContain(node.Logs.Messages, m => m.Contains("Listening for stop requests"));
    }
}

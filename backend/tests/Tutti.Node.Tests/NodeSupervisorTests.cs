// Traces to: L2-041 AC1-AC2 (Windows: the tray supervises the node)
using Microsoft.Extensions.Time.Testing;
using Tutti.Service;

namespace Tutti.Node.Tests;

public sealed class NodeSupervisorTests
{
    private sealed class FakeProcess : INodeProcess
    {
        private readonly TaskCompletionSource<int> _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<int> Exited => _exit.Task;
        public bool StopRequested { get; private set; }
        public bool Killed { get; private set; }
        public bool ExitOnStop { get; init; } = true;
        public void Crash(int code = -1) => _exit.TrySetResult(code);
        public void RequestStop() { StopRequested = true; if (ExitOnStop) _exit.TrySetResult(0); }
        public void Kill() { Killed = true; _exit.TrySetResult(1); }
        public void Dispose() { }
    }

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly List<FakeProcess> _started = [];
    private readonly List<string> _log = [];
    private readonly List<NodeState> _states = [];
    private bool _exitOnStop = true;

    private NodeSupervisor Supervisor()
    {
        var supervisor = new NodeSupervisor(() => { var p = new FakeProcess { ExitOnStop = _exitOnStop }; _started.Add(p); return p; }, _time, _log.Add);
        supervisor.StateChanged += _states.Add;
        return supervisor;
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(5);
        Assert.True(condition());
    }

    // L2-041 AC1: back within 10 s of a crash.
    [Fact]
    public async Task A_crashed_node_is_started_again_after_2_seconds()
    {
        using var stop = new CancellationTokenSource();
        var run = Supervisor().RunAsync(stop.Token);
        await Until(() => _started.Count == 1);

        _started[0].Crash(-1073741819);
        await Until(() => _states.LastOrDefault() == NodeState.Restarting);
        _time.Advance(TimeSpan.FromMilliseconds(1999));
        await Task.Delay(50);
        Assert.Single(_started);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        await Until(() => _started.Count == 2);
        Assert.Equal(NodeState.Running, _states.Last());
        Assert.Contains(_log, l => l.Contains("exited with code -1073741819") && l.Contains("again in 2 s"));

        stop.Cancel();
        await run;
    }

    [Fact]
    public async Task A_node_that_keeps_exiting_is_started_again_only_once_a_minute()
    {
        using var stop = new CancellationTokenSource();
        var run = Supervisor().RunAsync(stop.Token);
        for (var i = 1; i <= 4; i++)
        {
            await Until(() => _started.Count == i);
            _started[i - 1].Crash(1);
            await Until(() => _states.Count(s => s == NodeState.Restarting) == i);
            _time.Advance(TimeSpan.FromSeconds(2));
        }
        await Until(() => _started.Count == 5);
        _started[4].Crash(1);
        await Until(() => _states.Count(s => s == NodeState.Restarting) == 5);
        _time.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(50);
        Assert.Equal(5, _started.Count);
        Assert.Contains(_log, l => l.Contains("again in 60 s"));
        _time.Advance(TimeSpan.FromSeconds(30));
        await Until(() => _started.Count == 6);

        stop.Cancel();
        await run;
    }

    // L2-041 AC2: Quit asks the node to stop and waits for its graceful stop.
    [Fact]
    public async Task Stopping_asks_the_node_to_stop_and_does_not_restart_it()
    {
        using var stop = new CancellationTokenSource();
        var run = Supervisor().RunAsync(stop.Token);
        await Until(() => _started.Count == 1);

        stop.Cancel();
        await run;

        Assert.True(_started[0].StopRequested);
        Assert.False(_started[0].Killed);
        Assert.Single(_started);
        Assert.Equal(NodeState.Stopped, _states.Last());
    }

    [Fact]
    public async Task A_node_that_does_not_stop_within_60_seconds_is_killed()
    {
        _exitOnStop = false;
        using var stop = new CancellationTokenSource();
        var run = Supervisor().RunAsync(stop.Token);
        await Until(() => _started.Count == 1);

        stop.Cancel();
        await Until(() => _started[0].StopRequested);
        _time.Advance(TimeSpan.FromSeconds(59));
        await Task.Delay(50);
        Assert.False(_started[0].Killed);
        _time.Advance(TimeSpan.FromSeconds(1));
        await run;
        Assert.True(_started[0].Killed);
        Assert.Contains(_log, l => l.Contains("did not stop within 60 s"));
    }

    [Theory]
    [InlineData(null, "http://localhost:7700")]
    [InlineData("8123", "http://localhost:8123")]
    [InlineData("not a port", "http://localhost:7700")]
    public void The_tray_shows_the_node_address(string? port, string expected) =>
        Assert.Equal(expected, NodeAddress.From(name => name == "Tutti__Web__Port" ? port : null));
}

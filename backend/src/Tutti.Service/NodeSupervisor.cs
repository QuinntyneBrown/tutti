namespace Tutti.Service;

/// <summary>A running Tutti.Node process, as the supervisor sees it.</summary>
public interface INodeProcess : IDisposable
{
    /// <summary>Completes with the exit code when the process ends.</summary>
    Task<int> Exited { get; }

    /// <summary>Asks the node to run its graceful stop (L2-041 AC2).</summary>
    void RequestStop();

    void Kill();
}

public enum NodeState { Running, Restarting, Stopped }

/// <summary>
/// Keeps the node running for the tray (L2-041 AC1): it starts the node, starts it again 2 s after any exit the tray did
/// not ask for, and after 5 starts within a minute waits a minute instead, so a broken install does not spin. Cancelling
/// <see cref="RunAsync"/> asks the node to stop and waits up to 60 s (its 30 s grace plus margin) before killing it.
/// </summary>
public sealed class NodeSupervisor(Func<INodeProcess> start, TimeProvider time, Action<string> log, string processName = "Tutti.Node")
{
    public static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan QuickStartWindow = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan BackoffDelay = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(60);
    public const int QuickStartLimit = 5;

    public event Action<NodeState>? StateChanged;

    public async Task RunAsync(CancellationToken stop)
    {
        var starts = new Queue<DateTimeOffset>();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var registration = stop.Register(() => stopped.TrySetResult());
        while (!stop.IsCancellationRequested)
        {
            using var process = start();
            starts.Enqueue(time.GetUtcNow());
            StateChanged?.Invoke(NodeState.Running);

            if (await Task.WhenAny(process.Exited, stopped.Task) != process.Exited)
            {
                process.RequestStop();
                if (await Task.WhenAny(process.Exited, Task.Delay(StopTimeout, time)) != process.Exited)
                {
                    log($"{processName} did not stop within {StopTimeout.TotalSeconds:0} s, so it was ended");
                    process.Kill();
                    await process.Exited;
                }
                break;
            }

            while (starts.Count > 0 && time.GetUtcNow() - starts.Peek() > QuickStartWindow) starts.Dequeue();
            var delay = starts.Count >= QuickStartLimit ? BackoffDelay : RestartDelay;
            log($"{processName} exited with code {process.Exited.Result}; starting it again in {delay.TotalSeconds:0} s");
            StateChanged?.Invoke(NodeState.Restarting);
            if (await Task.WhenAny(Task.Delay(delay, time), stopped.Task) == stopped.Task) break;
        }
        StateChanged?.Invoke(NodeState.Stopped);
    }
}

/// <summary>The node's local address, for the tray: <c>Tutti__Web__Port</c> if it holds a port, otherwise 7700 (L2-042).</summary>
public static class NodeAddress
{
    public const int DefaultPort = 7700;

    public static string From(Func<string, string?> environment) =>
        $"http://localhost:{(int.TryParse(environment("Tutti__Web__Port"), out var port) && port is > 0 and < 65536 ? port : DefaultPort)}";

    /// <summary>The address shown in the tray: the local HTTPS gateway URL when configured, else loopback HTTP (L2-058 AC7).</summary>
    public static string DisplayAddress(Func<string, string?> environment, GatewayConfig? gateway) =>
        gateway is not null ? gateway.PublicUrl : From(environment);
}

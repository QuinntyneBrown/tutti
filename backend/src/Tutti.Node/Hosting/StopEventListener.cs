namespace Tutti.Node.Hosting;

/// <summary>
/// On Windows, runs the graceful stop when the named event in <see cref="ServiceOptions.StopEvent"/> is set (L2-041 AC2).
/// The Tutti tray creates the event and starts the node with its name; its Quit sets it.
/// </summary>
public sealed class StopEventListener(string? name, IHostApplicationLifetime lifetime, ILogger<StopEventListener> logger) : IHostedService
{
    private EventWaitHandle? _event;
    private RegisteredWaitHandle? _wait;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || !OperatingSystem.IsWindows()) return Task.CompletedTask;
        try
        {
            _event = new EventWaitHandle(false, EventResetMode.ManualReset, name);
            _wait = ThreadPool.RegisterWaitForSingleObject(_event, (_, _) =>
            {
                logger.LogInformation("Stop requested by the Tutti tray");
                lifetime.StopApplication();
            }, null, Timeout.Infinite, executeOnlyOnce: true);
            logger.LogInformation("Listening for stop requests on {Event}", name);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            logger.LogWarning(e, "Could not listen for stop requests on {Event}; stop the node with its tray or Task Manager", name);
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _wait?.Unregister(null);
        _event?.Dispose();
        return Task.CompletedTask;
    }
}

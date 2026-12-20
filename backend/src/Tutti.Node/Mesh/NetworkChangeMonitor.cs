using System.Threading.Channels;
using Tutti.Node.Presence;
using Tutti.Node.Seams;

namespace Tutti.Node.Mesh;

/// <summary>
/// Interface changes, sleep and wake (L2-044): after a network address change or a wake from sleep, selects the
/// interfaces again, rebinds the transport (joining the group again) and announces at once, without restarting the
/// mesh session. Events that come in a burst are handled once.
/// </summary>
public sealed class NetworkChangeMonitor(
    INetworkEvents events,
    INetworkInterfaces interfaces,
    MeshOptions options,
    MeshNetworkStatus status,
    IServiceProvider services,
    AnnounceSignal announce,
    TimeProvider time,
    ILogger<NetworkChangeMonitor> logger) : BackgroundService
{
    /// <summary>How long to wait for a burst of events to end, so the address has settled.</summary>
    public static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);

    private readonly Channel<NetworkEventKind> _queue = Channel.CreateUnbounded<NetworkEventKind>();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        void OnEvent(NetworkEventKind kind) => _queue.Writer.TryWrite(kind);
        try { events.Occurred += OnEvent; }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or PlatformNotSupportedException)
        {
            logger.LogWarning(ex, "Network change notifications are unavailable; the node will not rebind after a network change");
            return;
        }
        try
        {
            while (await _queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(Settle, time, stoppingToken);
                var resumed = false;
                while (_queue.Reader.TryRead(out var kind)) resumed |= kind == NetworkEventKind.Resumed;
                try { Rejoin(resumed); }
                catch (Exception ex) { logger.LogWarning(ex, "Could not rejoin the mesh after a network change"); }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            events.Occurred -= OnEvent;
        }
    }

    private void Rejoin(bool resumed)
    {
        var cause = resumed ? "Woke from sleep" : "Network address changed";
        InterfaceSelection selection;
        try { selection = InterfaceSelector.Select(interfaces.List(), options.Interface); }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or PlatformNotSupportedException)
        {
            selection = new InterfaceSelection(MeshModes.Isolated, [], ex.Message);
        }
        status.Set(selection);
        services.GetRequiredService<IMeshTransport>().Rebind(selection.Interfaces);
        announce.Now();
        if (selection.Mode == MeshModes.Connected)
            logger.LogInformation("{Cause}; rejoined the mesh on {Interfaces}", cause,
                string.Join(", ", selection.Interfaces.Select(i => $"{i.Name} ({i.Address})")));
        else
            logger.LogWarning("{Cause}; no usable network interface, so the node runs in {Mode} mode", cause, selection.Mode);
    }
}

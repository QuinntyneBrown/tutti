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

    private int _attempt;
    private long _next;
    public DateTimeOffset? NextAttempt
    {
        get
        {
            var ticks = Interlocked.Read(ref _next);
            return ticks > 0 ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;
        }
        private set => Interlocked.Exchange(ref _next, value?.UtcTicks ?? 0);
    }
    public int Attempts => _attempt;
    public bool Request() => Enqueue(NetworkEventKind.AddressChanged);

    private async Task Watch(CancellationToken token)
    {
        var peers = services.GetRequiredService<PeerTable>();
        var factory = services.GetRequiredService<Factory.CurrentFactory>();
        var history = services.GetRequiredService<Api.RecoveryHistory>();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), time);
        while (await timer.WaitForNextTickAsync(token))
        {
            var known = peers.Snapshot();
            if (factory.Membership is null || status.Current.Mode != MeshModes.Connected ||
                known.Count == 0 || (known.Any(p => p.Status != PeerStatus.Offline) && !peers.HasMissingAnnouncements()))
            {
                if (_attempt > 0 && known.Any(p => p.Status == PeerStatus.Online))
                    history.Record("recovered", _attempt);
                _attempt = 0;
                NextAttempt = null;
                continue;
            }
            var now = time.GetUtcNow();
            if (NextAttempt > now) continue;
            if (_attempt >= 3) _attempt = 0;
            _attempt++;
            NextAttempt = now.AddSeconds((_attempt == 3 ? 300 : 10 * _attempt) + Random.Shared.Next(1, 5));
            history.Record("renew-membership", _attempt);
            if (factory.Membership is null) continue;
            Request();
        }
    }

    private readonly Channel<(NetworkEventKind Kind, long At)> _queue =
        Channel.CreateUnbounded<(NetworkEventKind, long)>();

    private bool Enqueue(NetworkEventKind kind) => _queue.Writer.TryWrite((kind, time.GetTimestamp()));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        void OnEvent(NetworkEventKind kind) => Enqueue(kind);
        using var watch = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        try { events.Occurred += OnEvent; }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or PlatformNotSupportedException)
        {
            logger.LogWarning(ex, "Network change notifications are unavailable; the node will not rebind after a network change");
            return;
        }
        var monitor = Watch(watch.Token);
        try
        {
            await foreach (var first in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                var resumed = first.Kind == NetworkEventKind.Resumed;
                var latest = first.At;
                while (true)
                {
                    while (_queue.Reader.TryRead(out var next))
                    {
                        resumed |= next.Kind == NetworkEventKind.Resumed;
                        latest = Math.Max(latest, next.At);
                    }

                    // Leave a second of the five-second target for announcement even under sustained churn.
                    var now = time.GetTimestamp();
                    var remaining = Settle - time.GetElapsedTime(latest, now);
                    var budget = TimeSpan.FromSeconds(4) - time.GetElapsedTime(first.At, now);
                    if (remaining <= TimeSpan.Zero || budget <= TimeSpan.Zero) break;
                    await Task.Delay(remaining < budget ? remaining : budget, time, stoppingToken);
                }
                stoppingToken.ThrowIfCancellationRequested();
                try { Rejoin(resumed); }
                catch (Exception ex) { logger.LogWarning(ex, "Could not rejoin the mesh after a network change"); }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            events.Occurred -= OnEvent;
            watch.Cancel();
            try { await monitor; } catch (OperationCanceledException) { }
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

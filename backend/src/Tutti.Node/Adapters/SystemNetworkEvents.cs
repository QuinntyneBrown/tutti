using System.Net.NetworkInformation;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>
/// The real <see cref="INetworkEvents"/> (L2-044). Address changes come from <see cref="NetworkChange"/>. A wake from
/// sleep is seen as a jump in the wall clock between ticks one second apart, which works on every operating system and
/// in a service without a window.
/// </summary>
public sealed class SystemNetworkEvents : INetworkEvents, IDisposable
{
    public static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);
    /// <summary>A gap this long between ticks means the computer was asleep.</summary>
    public static readonly TimeSpan SleepGap = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _gate = new();
    private Action<NetworkEventKind>? _handlers;
    private bool _started;

    public event Action<NetworkEventKind>? Occurred
    {
        add
        {
            lock (_gate)
            {
                _handlers += value;
                if (_started) return;
                _started = true;
            }
            // Listening is passive: it changes nothing on the computer, so tests that build the real host may do it.
            NetworkChange.NetworkAddressChanged += OnAddressChanged;
            _ = WatchForSleepAsync(_stop.Token);
        }
        remove
        {
            lock (_gate) _handlers -= value;
        }
    }

    private void OnAddressChanged(object? sender, EventArgs e) => Raise(NetworkEventKind.AddressChanged);

    private void Raise(NetworkEventKind kind)
    {
        Action<NetworkEventKind>? handlers;
        lock (_gate) handlers = _handlers;
        handlers?.Invoke(kind);
    }

    private async Task WatchForSleepAsync(CancellationToken ct)
    {
        var last = DateTimeOffset.UtcNow;
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(Tick, ct); }
            catch (OperationCanceledException) { return; }
            var now = DateTimeOffset.UtcNow;
            if (now - last > SleepGap) Raise(NetworkEventKind.Resumed);
            last = now;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        NetworkChange.NetworkAddressChanged -= OnAddressChanged;
    }
}

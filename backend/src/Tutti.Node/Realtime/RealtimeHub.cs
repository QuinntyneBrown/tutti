using System.Collections.Concurrent;
using System.Threading.Channels;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;

namespace Tutti.Node.Realtime;

/// <summary>
/// Fans changed scopes out to every open <c>/api/events</c> stream (L2-033). Each subscriber has
/// its own bounded buffer of the <see cref="BufferSize"/> newest events, so a stalled browser
/// tab costs a fixed amount of memory and never slows anyone else down.
/// </summary>
public sealed class RealtimeHub
{
    public const int BufferSize = 64;

    private readonly ConcurrentDictionary<Subscription, byte> _subscribers = new();

    public int SubscriberCount => _subscribers.Count;

    public Subscription Subscribe()
    {
        var channel = Channel.CreateBounded<IReadOnlyCollection<string>>(new BoundedChannelOptions(BufferSize)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });
        var subscription = new Subscription(channel, this);
        _subscribers[subscription] = 0;
        return subscription;
    }

    public void Broadcast(IReadOnlyCollection<string> scopes)
    {
        foreach (var subscriber in _subscribers.Keys) subscriber.Write(scopes);
    }

    private void Remove(Subscription subscription) => _subscribers.TryRemove(subscription, out _);

    public sealed class Subscription : IDisposable
    {
        private readonly Channel<IReadOnlyCollection<string>> _channel;
        private readonly RealtimeHub _hub;

        internal Subscription(Channel<IReadOnlyCollection<string>> channel, RealtimeHub hub)
        {
            _channel = channel;
            _hub = hub;
        }

        public ChannelReader<IReadOnlyCollection<string>> Reader => _channel.Reader;

        internal void Write(IReadOnlyCollection<string> scopes) => _channel.Writer.TryWrite(scopes);

        public void Dispose()
        {
            _hub.Remove(this);
            _channel.Writer.TryComplete();
        }
    }
}

/// <summary>The production <see cref="IRealtimeNotifier"/>: publishes straight to the hub.</summary>
public sealed class RealtimeNotifier(RealtimeHub hub) : IRealtimeNotifier
{
    public void Publish(IReadOnlyCollection<string> scopes) => hub.Broadcast(scopes);
}

/// <summary>Turns ledger changes into scope notifications: <c>jobs</c> and <c>job:&lt;id&gt;</c>.</summary>
public sealed class LedgerChangeFeed(LedgerStore store, IRealtimeNotifier notifier) : IHostedService
{
    private void OnHistoryChanged() => notifier.Publish(["jobs", "workflows"]);
    private void OnChanged(JobState job) => notifier.Publish(["jobs", $"job:{job.JobId}"]);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        store.HistoryChanged += OnHistoryChanged;
        store.JobChanged += OnChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        store.HistoryChanged -= OnHistoryChanged;
        store.JobChanged -= OnChanged;
        return Task.CompletedTask;
    }
}

/// <summary>
/// Publishes the <c>factory</c> scope when this node joins, leaves or creates a factory, when the secret rotates, and
/// when it learns its secret changed (L2-007 AC3), so the page reloads <c>GET /api/factory</c> (issue 067).
/// </summary>
public sealed class FactoryChangeFeed(Factory.CurrentFactory factory, IRealtimeNotifier notifier) : IHostedService
{
    private static readonly string[] Scope = ["factory"];

    private void OnChanged(Factory.FactoryMembership? _) => notifier.Publish(Scope);

    private void OnSecretChanged(bool _) => notifier.Publish(Scope);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        factory.Changed += OnChanged;
        factory.Rotated += OnChanged;
        factory.SecretChangedChanged += OnSecretChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        factory.Changed -= OnChanged;
        factory.Rotated -= OnChanged;
        factory.SecretChangedChanged -= OnSecretChanged;
        return Task.CompletedTask;
    }
}

namespace Tutti.Node.Clients;

/// <summary>
/// The event streams each client token holds open (L2-070): at most <see cref="MaxPerToken"/>, and all of them closed
/// when the token is revoked.
/// </summary>
public sealed class ClientStreams
{
    public const int MaxPerToken = 20;

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, List<Lease>> _open = [];

    /// <summary>A place for one more stream, or null when the token already holds <see cref="MaxPerToken"/>.</summary>
    public Lease? TryOpen(Guid clientId)
    {
        lock (_gate)
        {
            if (!_open.TryGetValue(clientId, out var leases)) _open[clientId] = leases = [];
            if (leases.Count >= MaxPerToken) return null;
            var lease = new Lease(this, clientId);
            leases.Add(lease);
            return lease;
        }
    }

    /// <summary>Closes every stream the token holds (L2-070 AC7).</summary>
    public void CloseAll(Guid clientId)
    {
        List<Lease> leases;
        lock (_gate)
        {
            if (!_open.Remove(clientId, out var open)) return;
            leases = open;
        }
        foreach (var lease in leases) lease.Close();
    }

    public int OpenCount(Guid clientId)
    {
        lock (_gate) return _open.TryGetValue(clientId, out var leases) ? leases.Count : 0;
    }

    private void Release(Lease lease)
    {
        lock (_gate)
            if (_open.TryGetValue(lease.ClientId, out var leases) && leases.Remove(lease) && leases.Count == 0)
                _open.Remove(lease.ClientId);
    }

    /// <summary>One open stream; <see cref="Closed"/> fires when the token is revoked. Dispose it when the stream ends.</summary>
    public sealed class Lease(ClientStreams owner, Guid clientId) : IDisposable
    {
        private readonly CancellationTokenSource _closed = new();

        public Guid ClientId { get; } = clientId;
        public CancellationToken Closed => _closed.Token;

        internal void Close()
        {
            try { _closed.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            owner.Release(this);
            _closed.Dispose();
        }
    }
}

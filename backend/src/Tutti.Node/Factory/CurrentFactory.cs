namespace Tutti.Node.Factory;

/// <summary>The factory this node belongs to: its ID, its name and its secret (L1-002).</summary>
public sealed record FactoryMembership(Guid FactoryId, string Name, byte[] Secret)
{
    /// <summary>Never prints the secret (L2-004 AC4).</summary>
    public override string ToString() => $"FactoryMembership {{ FactoryId = {FactoryId}, Name = {Name} }}";
}

/// <summary>
/// The current membership, or none. Creating, joining and leaving a factory (038-041) set and clear it;
/// presence (032) and replication wait on it.
/// </summary>
public sealed class CurrentFactory
{
    private readonly Lock _gate = new();
    private FactoryMembership? _membership;
    private TaskCompletionSource<FactoryMembership> _joined = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public FactoryMembership? Membership
    {
        get { lock (_gate) return _membership; }
    }

    /// <summary>Raised after the membership is set or cleared.</summary>
    public event Action<FactoryMembership?>? Changed;

    public void Set(FactoryMembership membership)
    {
        lock (_gate)
        {
            _membership = membership;
            if (!_joined.TrySetResult(membership))
            {
                _joined = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _joined.SetResult(membership);
            }
        }
        Changed?.Invoke(membership);
    }

    public void Clear()
    {
        lock (_gate)
        {
            _membership = null;
            if (_joined.Task.IsCompleted) _joined = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        Changed?.Invoke(null);
    }

    /// <summary>Completes when the node is a member of a factory.</summary>
    public Task<FactoryMembership> WaitAsync(CancellationToken cancellationToken)
    {
        Task<FactoryMembership> joined;
        lock (_gate) joined = _joined.Task;
        return joined.WaitAsync(cancellationToken);
    }
}

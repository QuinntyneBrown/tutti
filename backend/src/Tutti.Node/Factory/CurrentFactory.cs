namespace Tutti.Node.Factory;

/// <summary>The factory this node belongs to: its ID, its name and its secret (L1-002).</summary>
public sealed record FactoryMembership(Guid FactoryId, string Name, byte[] Secret)
{
    /// <summary>The epoch of the rotation that made this secret, or 0 for the first secret (L2-007).</summary>
    public long Epoch { get; init; }

    /// <summary>The previous secret's factory ID and secret, kept to recognise stale traffic (L2-007).</summary>
    public Guid? RetiredFactoryId { get; init; }

    public byte[]? RetiredSecret { get; init; }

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

    /// <summary>Raised after the secret rotated: the same factory under a new key (L2-007). Presence keeps its session.</summary>
    public event Action<FactoryMembership>? Rotated;

    private bool _secretChanged;

    /// <summary>A peer said this node's key is retired: it missed a rotation (L2-007 AC3).</summary>
    public bool SecretChanged
    {
        get { lock (_gate) return _secretChanged; }
    }

    /// <summary>Raised when <see cref="SecretChanged"/> flips.</summary>
    public event Action<bool>? SecretChangedChanged;

    public void MarkSecretChanged(bool changed = true)
    {
        bool flipped;
        lock (_gate)
        {
            var now = changed && _membership is not null;
            flipped = now != _secretChanged;
            _secretChanged = now;
        }
        if (flipped) SecretChangedChanged?.Invoke(changed);
    }

    /// <summary>Replaces the membership after a rotation, without restarting presence.</summary>
    public void Rotate(FactoryMembership membership)
    {
        lock (_gate)
        {
            _membership = membership;
            if (_joined.Task.IsCompleted) _joined = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _joined.SetResult(membership);
        }
        Rotated?.Invoke(membership);
    }

    public void Set(FactoryMembership membership)
    {
        lock (_gate)
        {
            _membership = membership;
            _secretChanged = false;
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
            _secretChanged = false;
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

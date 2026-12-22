namespace Tutti.Node.Health;

public enum HealthState { Healthy, Degraded, Unhealthy }

/// <summary>Health of one part of the node, for example storage.</summary>
public sealed record ComponentHealth(HealthState Status, string? Detail = null);

/// <summary>The node's current health, written at start-up and read by /api/health.</summary>
public sealed class NodeHealth
{
    private volatile ComponentHealth _storage = new(HealthState.Unhealthy, "Storage has not been opened yet.");

    public ComponentHealth Storage => _storage;

    /// <summary>True when storage is usable. The mesh shall not start while this is false (L2-018 AC3).</summary>
    public bool CanJoinMesh => _storage.Status == HealthState.Healthy;

    public event Action<ComponentHealth>? StorageChanged;

    public void SetStorage(ComponentHealth health)
    {
        _storage = health;
        StorageChanged?.Invoke(health);
    }

    public HealthState Overall => _storage.Status;
}

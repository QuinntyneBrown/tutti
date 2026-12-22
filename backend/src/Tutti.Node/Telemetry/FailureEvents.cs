using System.Threading.Channels;
using Tutti.Node.Factory;
using Tutti.Node.Presence;
using Tutti.Node.Health;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Telemetry;

public enum FailureEventType
{
    JobFailed,
    NodeFailed,
    NetworkFailed,
    CommandFailed,
}

/// <summary>
/// Emits one best-effort APID 21 packet per distinct failure occurrence, sanitizing reasons through
/// <see cref="Redactor"/>, suppressing repeats while the same fault remains active, and assigning a
/// fresh event ID on recurrence after recovery (L2-241). Never replays failures on cyclic ticks.
/// </summary>
public sealed class FailureEvents(TelemetryLink link, CurrentNode node, Redactor redactor, TimeProvider clock)
{
    private const int MaxReasonLength = 400;
    private readonly Lock _gate = new();
    private readonly Dictionary<(FailureEventType Type, string Key), Guid> _active = [];

    public Guid? Report(
        FailureEventType type,
        string faultKey,
        string operation,
        string severity,
        string errorCode,
        string? reason,
        Guid? jobId = null,
        Guid? commandId = null)
    {
        var key = (type, faultKey);
        Guid eventId;
        lock (_gate)
        {
            if (_active.ContainsKey(key)) return null;
            eventId = Guid.NewGuid();
            _active[key] = eventId;
        }

        Send(new(type.ToString(), eventId, clock.GetUtcNow().ToUnixTimeMilliseconds(),
            node.Identity?.NodeId, operation, severity, errorCode, reason ?? "", jobId, null, commandId, null, null));
        return eventId;
    }

    internal void Send(FailurePacket packet) =>
        link.Send(21, packet.UtcMs, packet with { Reason = Sanitize(packet.Reason) });

    public bool Clear(FailureEventType type, string faultKey)
    {
        lock (_gate) return _active.Remove((type, faultKey));
    }

    public bool IsActive(FailureEventType type, string faultKey)
    {
        lock (_gate) return _active.ContainsKey((type, faultKey));
    }

    private string Sanitize(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return "";
        var redacted = redactor.Redact(reason.Trim());
        return redacted.Length <= MaxReasonLength ? redacted : redacted[..MaxReasonLength];
    }
}

internal sealed record FailurePacket(string EventType, Guid EventId, long UtcMs, Guid? NodeId, string Operation,
    string Severity, string ErrorCode, string Reason, Guid? JobId, long? LedgerSequence,
    Guid? CommandId, Guid? NetworkId, Guid? PeerId);

/// <summary>Observe transitions at their source. Never reconstruct failures from cyclic state.</summary>
public sealed class FailureObserver(FailureEvents sender, TelemetryOptions options, TelemetryLink link, TimeProvider clock,
    CurrentNode node, CurrentFactory factory, NodeHealth health, MeshNetworkStatus network,
    PeerTable peers, LocalLedger ledger, CommandSlot commands, IEnumerable<IStateSource> sources) : BackgroundService
{
    readonly Channel<FailurePacket> events = Channel.CreateBounded<FailurePacket>(256);
    int storageDown, networkDown;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        if (options.Destination == null) return Task.CompletedTask;
        health.StorageChanged += Storage;
        network.Changed += Network;
        peers.DeliveryFailed += Peer;
        ledger.Recorded += Recorded;
        commands.Failed += Command;
        foreach (var source in sources.OfType<SampleSource>()) source.SamplingFailed += Sampling;
        Storage(health.Storage);
        Network(network.Current);
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        health.StorageChanged -= Storage;
        network.Changed -= Network;
        peers.DeliveryFailed -= Peer;
        ledger.Recorded -= Recorded;
        commands.Failed -= Command;
        foreach (var source in sources.OfType<SampleSource>()) source.SamplingFailed -= Sampling;
        events.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await link.Bound.WaitAsync(stoppingToken);
        await foreach (var item in events.Reader.ReadAllAsync(stoppingToken))
            sender.Send(item);
    }

    void Emit(string type, string operation, string code, string reason, Guid? jobId = null,
        long? sequence = null, Guid? commandId = null, Guid? networkId = null, Guid? peerId = null)
    {
        if (node.Identity is not { } identity) return;
        events.Writer.TryWrite(new(type, Guid.NewGuid(), clock.GetUtcNow().ToUnixTimeMilliseconds(),
            identity.NodeId, operation, type switch { "NodeFailed" => "critical", "NetworkFailed" => "warning", _ => "error" },
            code, reason, jobId, sequence, commandId,
            networkId ?? factory.Membership?.FactoryId, peerId));
    }

    void Storage(ComponentHealth state)
    {
        bool down = state.Status == HealthState.Unhealthy;
        if (Interlocked.Exchange(ref storageDown, down ? 1 : 0) == 0 && down)
            Emit("NodeFailed", "storage", "storage-unhealthy", "Node storage is unavailable");
    }

    void Network(InterfaceSelection selection)
    {
        bool down = selection.Mode is MeshModes.Isolated or MeshModes.InterfaceNotFound || selection.Error != null;
        if (Interlocked.Exchange(ref networkDown, down ? 1 : 0) == 0 && down)
            Emit("NetworkFailed", "mesh", selection.Mode, "Mesh network unavailable");
    }

    void Peer(Guid id) =>
        Emit("NetworkFailed", "Send", "PeerUnreachable", "Peer delivery failed", peerId: id);

    void Sampling(SampleSource source) =>
        Emit("NodeFailed", source.GetType().Name, "SamplingFailed", "State sampling failed");

    void Command(CommandState state) =>
        Emit("CommandFailed", state.Command, state.Status == "TimedOut" ? "command-timed-out" : "command-failed",
            state.Status == "TimedOut" ? "Command timed out" : "Command execution failed",
            state.JobId, commandId: state.Id, networkId: state.NetworkId);

    void Recorded(LedgerEvent entry)
    {
        if (entry is JobCompleted { Outcome: JobOutcome.Failed } failed)
            Emit("JobFailed", "Execute", failed.ExitCode is int exit ? $"exit-{exit}" : "job-failed",
                "Job execution failed", entry.JobId, entry.Sequence);
        else if (entry is JobRequeued { ConsumesAttempt: true })
            Emit("JobFailed", "Execute", "AttemptLost", "Job attempt interrupted", entry.JobId, entry.Sequence);
    }
}

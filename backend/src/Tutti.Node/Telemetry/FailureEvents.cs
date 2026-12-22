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

        var utcMs = clock.GetUtcNow().ToUnixTimeMilliseconds();
        var safeReason = Sanitize(reason);
        link.Send(21, utcMs, new
        {
            eventType = type.ToString(),
            eventId,
            utcMs,
            nodeId = node.Identity?.NodeId,
            operation,
            jobId,
            commandId,
            severity,
            errorCode,
            reason = safeReason,
        });
        return eventId;
    }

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

/// <summary>
/// Watches node command failures, failed jobs, storage health and mesh faults and forwards distinct
/// failure transitions to <see cref="FailureEvents"/> (L2-241).
/// </summary>
public sealed class FailureObserver(
    FailureEvents events,
    CommandSlot commandSlot,
    LedgerStore ledgerStore,
    NodeHealth nodeHealth,
    MeshNetworkStatus meshStatus,
    TimeProvider clock) : BackgroundService
{
    private static readonly TimeSpan HealthPollInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        commandSlot.Failed += OnCommandFailed;
        ledgerStore.JobChanged += OnJobChanged;
        try
        {
            CheckHealthAndNetwork();
            while (!stoppingToken.IsCancellationRequested)
            {
                try { await Task.Delay(HealthPollInterval, clock, stoppingToken); }
                catch (OperationCanceledException) { break; }
                CheckHealthAndNetwork();
            }
        }
        finally
        {
            commandSlot.Failed -= OnCommandFailed;
            ledgerStore.JobChanged -= OnJobChanged;
        }
    }

    private void OnCommandFailed(CommandState state)
    {
        events.Report(
            FailureEventType.CommandFailed,
            $"cmd:{state.Id}",
            state.Command,
            "error",
            state.Status == "TimedOut" ? "command-timed-out" : "command-failed",
            $"Command {state.Command} ended with {state.Status}",
            commandId: state.Id);
    }

    private void OnJobChanged(JobState job)
    {
        if (job.Status == JobStatus.Failed)
        {
            var code = job.Result?.ExitCode is int exit ? $"exit-{exit}" : "job-failed";
            var reason = job.Reason ?? job.Result?.Summary ?? "Job failed";
            events.Report(
                FailureEventType.JobFailed,
                $"job:{job.JobId}:{job.AttemptCount}",
                job.Draft.Kind.ToString(),
                "error",
                code,
                reason,
                jobId: job.JobId);
        }
        else if (job.Status is JobStatus.Queued or JobStatus.Running or JobStatus.Succeeded)
        {
            events.Clear(FailureEventType.JobFailed, $"job:{job.JobId}:{job.AttemptCount}");
        }
    }

    public void CheckHealthAndNetwork()
    {
        if (nodeHealth.Storage.Status == HealthState.Unhealthy)
        {
            events.Report(
                FailureEventType.NodeFailed,
                "storage",
                "storage",
                "critical",
                "storage-unhealthy",
                nodeHealth.Storage.Detail ?? "Storage is unhealthy");
        }
        else
        {
            events.Clear(FailureEventType.NodeFailed, "storage");
        }

        var mesh = meshStatus.Current;
        if (mesh.Mode is MeshModes.Isolated or MeshModes.InterfaceNotFound || mesh.Error is not null)
        {
            events.Report(
                FailureEventType.NetworkFailed,
                "mesh",
                "mesh",
                "warning",
                mesh.Mode,
                mesh.Error ?? $"Mesh is {mesh.Mode}");
        }
        else if (mesh.Mode == MeshModes.Connected)
        {
            events.Clear(FailureEventType.NetworkFailed, "mesh");
        }
    }
}

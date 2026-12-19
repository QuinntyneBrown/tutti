using System.Text.Json;
using System.Text.Json.Serialization;
using Tutti.Node.Jobs;

namespace Tutti.Node.Ledger;

/// <summary>
/// One entry in the replicated job ledger (L2-016). Every event names its job, the node that wrote
/// it (<see cref="Origin"/>), that node's gap-free sequence number from 1, and a hybrid-logical-clock
/// timestamp (<see cref="HybridTimestamp"/>). (Origin, Sequence) identifies an event factory-wide.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(JobCreated), nameof(JobCreated))]
[JsonDerivedType(typeof(JobClaimIntent), nameof(JobClaimIntent))]
[JsonDerivedType(typeof(JobClaimed), nameof(JobClaimed))]
[JsonDerivedType(typeof(JobStarted), nameof(JobStarted))]
[JsonDerivedType(typeof(JobHeartbeat), nameof(JobHeartbeat))]
[JsonDerivedType(typeof(JobCompleted), nameof(JobCompleted))]
[JsonDerivedType(typeof(JobCancelRequested), nameof(JobCancelRequested))]
[JsonDerivedType(typeof(JobCancelled), nameof(JobCancelled))]
[JsonDerivedType(typeof(JobRequeued), nameof(JobRequeued))]
[JsonDerivedType(typeof(JobSuperseded), nameof(JobSuperseded))]
public abstract record LedgerEvent
{
    public Guid JobId { get; init; }
    public Guid Origin { get; init; }
    public long Sequence { get; init; }
    public long Timestamp { get; init; }

    [JsonIgnore] public string Type => GetType().Name;

    /// <summary>The wall-clock part of <see cref="Timestamp"/>, for people reading the history (L2-053).</summary>
    public DateTimeOffset At => HybridTimestamp.ToDateTime(Timestamp);
}

/// <summary>A job was submitted. It starts <c>Blocked</c> when it has dependencies, otherwise <c>Queued</c>.</summary>
public sealed record JobCreated : LedgerEvent
{
    public JobDraft Draft { get; init; } = new();
    public Guid? RetryOf { get; init; }
}

/// <summary>A node wants to run a queued job; the claim window decides between intents (L2-023).</summary>
public sealed record JobClaimIntent : LedgerEvent
{
    public Guid Node { get; init; }
}

/// <summary>The node won the claim and owns the run.</summary>
public sealed record JobClaimed : LedgerEvent
{
    public Guid Node { get; init; }
}

/// <summary>The agent process started on the claiming node.</summary>
public sealed record JobStarted : LedgerEvent
{
    public Guid Node { get; init; }
}

/// <summary>The run's node is still alive (L2-025).</summary>
public sealed record JobHeartbeat : LedgerEvent
{
    public Guid Node { get; init; }
}

public enum JobOutcome { Succeeded, Failed }

/// <summary>
/// The run on <see cref="Node"/> ended. Another node may write it (an expired lease), so
/// <see cref="Node"/> names the run it concludes; it is ignored for any other run.
/// </summary>
public sealed record JobCompleted : LedgerEvent
{
    public Guid Node { get; init; }
    public JobOutcome Outcome { get; init; }
    public string? Summary { get; init; }
    public int? ExitCode { get; init; }
    public string? Branch { get; init; }
    public string? HeadCommit { get; init; }
}

public sealed record JobCancelRequested : LedgerEvent;

public sealed record JobCancelled : LedgerEvent
{
    public string? Reason { get; init; }
}

/// <summary>
/// The run on <see cref="Node"/> is handed back to the queue. <see cref="ConsumesAttempt"/> is false
/// only when the owner hands work back on purpose (leaving the factory, L2-006 AC2).
/// </summary>
public sealed record JobRequeued : LedgerEvent
{
    public Guid Node { get; init; }
    public string? Reason { get; init; }
    public bool ConsumesAttempt { get; init; } = true;
}

/// <summary>The job duplicates <see cref="By"/>, which runs instead (L2-021 AC3).</summary>
public sealed record JobSuperseded : LedgerEvent
{
    public Guid By { get; init; }
}

/// <summary>JSON settings shared by the ledger store, the API and the mesh.</summary>
public static class LedgerJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}

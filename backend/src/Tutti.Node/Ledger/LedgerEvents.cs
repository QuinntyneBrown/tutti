using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Tutti.Node.Jobs;

namespace Tutti.Node.Ledger;

/// <summary>
/// One entry in the replicated job ledger (L2-016). Every event names its job, the node that wrote
/// it (<see cref="Origin"/>), that node's gap-free sequence number from 1 (negative for local work), and a hybrid-logical-clock
/// timestamp (<see cref="HybridTimestamp"/>). (Origin, Sequence) identifies an event factory-wide.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HistoryCleared), nameof(HistoryCleared))]
[JsonDerivedType(typeof(ErasedSequence), nameof(ErasedSequence))]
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
[JsonDerivedType(typeof(JobSnapshot), nameof(JobSnapshot))]
[JsonDerivedType(typeof(JobKeyReceived), nameof(JobKeyReceived))]
[JsonDerivedType(typeof(CallbackAttempted), nameof(CallbackAttempted))]
[JsonDerivedType(typeof(JobWorkflowDependenciesMet), nameof(JobWorkflowDependenciesMet))]
[JsonDerivedType(typeof(JobMessageSent), nameof(JobMessageSent))]
[JsonDerivedType(typeof(JobMessageHandled), nameof(JobMessageHandled))]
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

// L2-310: a durable cutoff and the payload-free positions served during gap repair.
public sealed record HistoryCleared : LedgerEvent;
public sealed record ErasedSequence : LedgerEvent;

/// <summary>A job was submitted. It starts <c>Blocked</c> when it has dependencies, otherwise <c>Queued</c>.</summary>
public sealed record JobCreated : LedgerEvent
{
    public JobDraft Draft { get; init; } = new();
    public Guid? RetryOf { get; init; }
    /// <summary>The client program that sent the job (L2-062), or null for a job from the UI.</summary>
    public JobClient? Client { get; init; }
    /// <summary>The client's Idempotency-Key (L2-068), or null.</summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>Where the client asked to be called back when the job ends (L2-073), or null. Its secret is never here.</summary>
    public string? CallbackUrl { get; init; }
}

/// <summary>
/// The computer that took the job tried its callback (L2-073), at its timestamp: what came back, in words and as a
/// status, and the callback's state after it. <see cref="Sent"/> is false when Tutti refused to send it.
/// </summary>
public sealed record CallbackAttempted : LedgerEvent
{
    public string Result { get; init; } = "";
    public int? Status { get; init; }
    public int? DurationMs { get; init; }
    public bool Delivered { get; init; }
    public bool Sent { get; init; }
    public string State { get; init; } = JobCallback.Waiting;
    /// <summary>The owner asked for this try with Send callback again (L2-074 AC7).</summary>
    public bool Manual { get; init; }
}

/// <summary>Summary of a whole workflow prerequisite that succeeded on the originating node (L2-325).</summary>
public sealed record WorkflowDependencyResult(Guid RunId, string Title, string Status, IReadOnlyList<Guid> TerminalJobIds);

/// <summary>Every workflow in a job's <c>dependsOnWorkflows</c> finished successfully on the originating node (L2-325).</summary>
public sealed record JobWorkflowDependenciesMet : LedgerEvent
{
    public IReadOnlyList<WorkflowDependencyResult> Workflows { get; init; } = [];
}

/// <summary>The job's Idempotency-Key arrived again and was answered with this job (L2-068); at its timestamp.</summary>
public sealed record JobKeyReceived : LedgerEvent
{
    public string? Key { get; init; }
}

/// <summary>A node wants to run a queued job; the claim window decides between intents (L2-023).</summary>
public sealed record JobClaimIntent : LedgerEvent
{
    public Guid Node { get; init; }
}

/// <summary>The node won the claim and owns the run.</summary>
public sealed record JobClaimed : LedgerEvent
{
    // @remove-when tutti-peers drops senders that omit RetryTimestamp on JobClaimed.
    /// <summary>Zero on first claim, otherwise the requeue HLC. Absent on legacy senders.</summary>
    public long? RetryTimestamp { get; init; }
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

    /// <summary>How long the computer slept before this heartbeat (L2-280).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long SleptMs { get; init; }

    /// <summary>What the agent reported about its run so far (L2-272).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Agents.AgentRun? Run { get; init; }
}

public enum JobOutcome { Succeeded, Failed }

/// <summary>
/// The run on <see cref="Node"/> ended. Another node may write it (an expired lease), so
/// <see cref="Node"/> names the run it concludes; it is ignored for any other run.
/// </summary>
public sealed record JobCompleted : LedgerEvent
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Finding[]? Findings { get; init; }
    public Guid Node { get; init; }
    public JobOutcome Outcome { get; init; }
    public string? Summary { get; init; }
    public int? ExitCode { get; init; }
    public string? Branch { get; init; }
    public string? HeadCommit { get; init; }

    /// <summary>The agent's answer from <c>TUTTI_OUTPUT_FILE</c>, redacted: a string for text, a JSON value for json (L2-065).</summary>
    public System.Text.Json.JsonElement? Output { get; init; }

    /// <summary>Where the output didn't match its schema, at most 20 (L2-066); null when it matched or had none.</summary>
    public IReadOnlyList<Jobs.OutputError>? OutputErrors { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ArtifactInfo>? Artifacts { get; init; }

    // @remove-when tutti-peers drops nodes that omit Cause on failed JobCompleted events.
    /// <summary>Why the run failed, from <see cref="FailureCauses"/> (L2-269); null for a success or from an older peer.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cause { get; init; }

    /// <summary>Whether a plain text result fell back to the log tail instead of a saved answer.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OutputFromSummary { get; init; }

    /// <summary>What the agent reported about its run (L2-272).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Agents.AgentRun? Run { get; init; }

    /// <summary>What a review-only job modified, committed or pushed (L2-338).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReviewViolation? ReviewViolation { get; init; }

    /// <summary>Results of owner-configured step verification commands (L2-339).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<JobCheckResult>? Checks { get; init; }
}

/// <summary>Result of one step verification command (L2-339).</summary>
public sealed record JobCheckResult(
    string Name,
    bool Passed,
    int? ExitCode,
    bool TimedOut,
    long DurationMs,
    string Output,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error = null);

/// <summary>Changes detected after a review-only job ran (L2-338).</summary>
public sealed record ReviewViolation(
    IReadOnlyList<string> ChangedFiles,
    IReadOnlyList<string> NewCommits,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PushedCommit = null);

public sealed record JobCancelRequested : LedgerEvent
{
    /// <summary>The client that asked, as it was then; null when the Tutti app asked (L2-067).</summary>
    public Jobs.JobClient? Client { get; init; }
}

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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Finding[]? Findings { get; init; }
    public Guid Node { get; init; }
    public string? Reason { get; init; }
    public bool ConsumesAttempt { get; init; } = true;

    /// <summary>
    /// No node claims the job before this (L2-270). Peers from before it ignore it: they can start the attempt early,
    /// which costs the wait but never an extra attempt or a second run.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? NotBefore { get; init; }

    /// <summary>How the attempt ended, for the next one (L2-270); null when the run was handed back on purpose.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FailedAttempt? Attempt { get; init; }

    /// <summary>What the agent reported about its run (L2-272).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Agents.AgentRun? Run { get; init; }

    /// <summary>
    /// Set for a job that hasn't started: whether it stays in the queue until the owner lets its workflow run go on
    /// (L2-282). It names no computer, so peers from before it ignore the event.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Hold { get; init; }
}

/// <summary>An attempt that ended without a result (L2-270): what the next attempt and the job's page need to know.</summary>
public sealed record FailedAttempt(string Cause, string? Summary = null, int? ExitCode = null)
{
    /// <summary>What was wrong with the answer, when it was refused.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Jobs.OutputError>? OutputErrors { get; init; }

    /// <summary>The commit the first attempt started from, and the last one it published to the target branch.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BaseCommit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PublishedCommit { get; init; }

    /// <summary>Whether an answer of this job was refused before, so it isn't asked for a third time.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OutputRefused { get; init; }

    /// <summary>Durable checkpoint artifacts saved by the failed attempt for reuse on retry or resume.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Jobs.ArtifactInfo>? Artifacts { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ArtifactNode { get; init; }

    /// <summary>The worker node where this failed attempt ran (L2-270 AC10).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Node { get; init; }
}

/// <summary>
/// Without <see cref="Node"/>: the job duplicates job <see cref="By"/>, which runs instead (L2-021 AC3).
/// With <see cref="Node"/>: that node's run lost a claim conflict to node <see cref="By"/> after a partition and was
/// stopped (L2-023 AC4); the job is unchanged.
/// </summary>
public sealed record JobSuperseded : LedgerEvent
{
    public Guid By { get; init; }
    public Guid? Node { get; init; }
}

/// <summary>A range of one origin's sequence numbers, <see cref="From"/> to <see cref="To"/> inclusive.</summary>
public sealed record SequenceRange(Guid Origin, long From, long To);

/// <summary>A message sent by the owner to steer a running job (L2-340).</summary>
public sealed record JobMessageSent : LedgerEvent
{
    public const int MaxLength = 4000;
    public Guid MessageId { get; init; }
    public string Text { get; init; } = "";
}

/// <summary>The running job's worker recorded whether a message was delivered or arrived too late (L2-340).</summary>
public sealed record JobMessageHandled : LedgerEvent
{
    public Guid MessageId { get; init; }
    public Guid Node { get; init; }
    public string Status { get; init; } = "";
}

/// <summary>
/// A finished job's events compacted to its final state (L2-019). It stands where the job's <see cref="JobCreated"/>
/// stood, with its origin and sequence, and replaces the job's other events, listed in <see cref="Covers"/>.
/// </summary>
public sealed record JobSnapshot : LedgerEvent
{
    public JobState State { get; init; } = new();
    public IReadOnlyList<SequenceRange> Covers { get; init; } = [];

    public bool Equals(JobSnapshot? other) =>
        other is not null && base.Equals(other) && JsonSerializer.Serialize(State, LedgerJson.Options) == JsonSerializer.Serialize(other.State, LedgerJson.Options)
        && Covers.SequenceEqual(other.Covers);

    public override int GetHashCode() => HashCode.Combine(JobId, Origin, Sequence, Timestamp);
}

/// <summary>JSON settings shared by the ledger store, the API and the mesh.</summary>
public static class LedgerJson
{
    public static JsonSerializerOptions Options { get; } = Create();
    internal static JsonSerializerOptions PublicOptions { get; } = Create(publicOutput: true);

    // L2-097. History can contain both JobCompleted and compacted JobSnapshot records.
    // Only the dedicated, authorized list routes expose the ledger's file descriptors.
    internal static void ConfigurePublic(JsonSerializerOptions options)
    {
        Configure(options);
        var resolver = options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver();
        options.TypeInfoResolver = resolver.WithAddedModifier(type =>
        {
            if (type.Type != typeof(JobCompleted) && type.Type != typeof(JobResult) && type.Type != typeof(FailedAttempt)) return;
            foreach (var property in type.Properties)
                if (property.Name is "artifacts" or "outputFromSummary" or "artifactNode")
                    property.ShouldSerialize = static (_, _) => false;
        });
    }

    private static void Configure(JsonSerializerOptions options)
    {
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    }

    private static JsonSerializerOptions Create(bool publicOutput = false)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        if (publicOutput) ConfigurePublic(options);
        else Configure(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}

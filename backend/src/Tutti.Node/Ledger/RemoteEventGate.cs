using Tutti.Node.Jobs;
using Tutti.Node.Mesh;

namespace Tutti.Node.Ledger;

public sealed record AdmitResult(int Stored, int Rejected);

/// <summary>
/// Checks ledger events from peers before they are stored (L2-046 AC3): the same rules as a local event,
/// including the draft rules of <c>POST /api/jobs</c> for <see cref="JobCreated"/>. Replication (044) admits
/// every received batch through here.
/// </summary>
public sealed class RemoteEventGate(LedgerStore store, MeshMetrics metrics, ILogger<RemoteEventGate> logger, IConfiguration? configuration = null,
    TimeProvider? time = null)
{
    public const string InvalidEvent = "invalid-event";

    /// <summary>The events of an origin that this node was sent and didn't accept lately, so it need not ask for them now (L2-360).</summary>
    public IReadOnlySet<long> Refused(Guid origin)
    {
        var since = _time.GetUtcNow() - AskAgainAfter;
        lock (_refused)
            return _refused.Where(r => r.Key.Origin == origin && r.Value > since).Select(r => r.Key.Sequence).ToHashSet();
    }

    /// <summary>What a node can't accept now may be fine later, for example once the computer it came from is fixed. An update restarts the node, which forgets all of it.</summary>
    public static readonly TimeSpan AskAgainAfter = TimeSpan.FromHours(1);
    private const int MaxRefused = 10_000;
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Dictionary<(Guid Origin, long Sequence), DateTimeOffset> _refused = [];

    /// <summary>Records an event that isn't stored. It is logged when it is new, and not each time a peer sends it.</summary>
    public void Refuse(Guid origin, long sequence, string problem)
    {
        metrics.Rejected(InvalidEvent);
        if (origin == Guid.Empty || sequence < 1)
        {
            logger.LogDebug("Rejected a ledger event without a place from a peer: {Problem}", problem);
            return;
        }
        var now = _time.GetUtcNow();
        lock (_refused)
        {
            if (_refused.TryGetValue((origin, sequence), out var at) && now - at < AskAgainAfter) return;
            if (_refused.Count >= MaxRefused)
                foreach (var old in _refused.Where(r => now - r.Value >= AskAgainAfter).Select(r => r.Key).ToArray()) _refused.Remove(old);
            if (_refused.Count < MaxRefused) _refused[(origin, sequence)] = now;
        }
        logger.LogWarning("Rejected ledger event {Origin}/{Sequence} from a peer: {Problem}", origin, sequence, problem);
    }

    /// <summary>Returns null for a valid event, or why it is not.</summary>
    public string? Check(LedgerEvent e)
    {
        if (e.JobId == Guid.Empty) return "jobId: empty";
        if (e.Origin == Guid.Empty) return "origin: empty";
        if (e.Sequence < 1) return "sequence: must be 1 or more";
        if (e.Timestamp <= 0) return "timestamp: must be positive";
        if (e is JobCreated { Draft.LocalOnly: true } or JobSnapshot { State.Draft.LocalOnly: true }
            || store.IsLocalOnly(e.JobId)) return "job: local only";
        if (e is JobCreated created)
        {
            if (created.Draft is null) return "draft: missing";
            var validation = JobDraftParser.Validate(created.Draft);
            if (!validation.IsValid)
                return string.Join("; ", validation.Errors.Select(kv => $"{kv.Key}: {string.Join(" ", kv.Value)}"));
            // A shared job's agent sees dependency summaries. A peer cannot use a known
            // local ID to copy a private result into a factory job.
            if (created.Draft.InputsFrom?.Contains(e.JobId) == true) return "inputsFrom: self reference";
            if (created.Draft.DependsOn?.Any(store.IsLocalOnly) == true) return "dependsOn: local only";
            if (created.Client is not null && created.Draft.DependsOnWorkflows is { Count: > 0 }) return "dependsOnWorkflows: owner only";
            if (CheckClient(created.Client) is { } client) return client;
        }
        if (e is JobWorkflowDependenciesMet met && CheckWorkflowResults(met.Workflows, requireAny: true) is { } wfProblem) return wfProblem;
        if (e is JobMessageSent msg && (msg.MessageId == Guid.Empty || string.IsNullOrWhiteSpace(msg.Text) || msg.Text.Length > JobMessageSent.MaxLength))
            return "message: invalid";
        if (e is JobMessageHandled handled && (handled.MessageId == Guid.Empty || handled.Status is not (JobMessage.Delivered or JobMessage.TooLate)))
            return "message: invalid handled status";
        if (e is JobRequeued { Attempt.Artifacts: { } checkpoint } &&
            !ArtifactInfo.IsValidIndex(checkpoint, configuration)) return "checkpoint: invalid index";
        if (e is JobCompleted { Artifacts: { } files } && !ArtifactInfo.IsValidIndex(files, configuration)) return "artifacts: invalid index";
        if (e is JobHeartbeat { Run.IsValid: false } or JobCompleted { Run.IsValid: false } or JobRequeued { Run.IsValid: false }
            or JobSnapshot { State.Run.IsValid: false }) return "run: invalid";
        if (e is JobSnapshot snapshot)
        {
            if (snapshot.State is null) return "state: missing";
            if (snapshot.State.JobId != e.JobId) return "state: names another job";
            if (!snapshot.State.Status.IsTerminal()) return "state: the job has not finished";
            if (snapshot.State.Draft is null || !JobDraftParser.Validate(snapshot.State.Draft).IsValid) return "state: invalid draft";
            if (snapshot.State.Draft.InputsFrom?.Contains(e.JobId) == true) return "state: self reference";
            if (snapshot.State.Draft.DependsOn?.Any(store.IsLocalOnly) == true) return "state: local dependency";
            if (CheckClient(snapshot.State.Client) is { } client) return $"state: {client}";
            if (snapshot.State.LastAttempt?.Artifacts is { } saved && !ArtifactInfo.IsValidIndex(saved, configuration))
                return "state: invalid checkpoint index";
            if (snapshot.State.Result?.Artifacts is { } index && !ArtifactInfo.IsValidIndex(index, configuration)) return "state: invalid artifact index";
            if (snapshot.State.WorkflowResults is { } wr && CheckWorkflowResults(wr, requireAny: false) is { } wrProblem) return $"state: {wrProblem}";
            if (snapshot.Covers is null || snapshot.Covers.Count > MaxCoveredRanges) return $"covers: at most {MaxCoveredRanges} ranges";
            if (snapshot.Covers.Any(r => r is null || r.Origin == Guid.Empty || r.From < 1 || r.To < r.From)) return "covers: invalid range";
        }
        return null;
    }

    private static string? CheckWorkflowResults(IReadOnlyList<WorkflowDependencyResult>? workflows, bool requireAny)
    {
        if (workflows is null || (requireAny && workflows.Count == 0) || workflows.Count > JobDraftParser.MaxDependencies)
            return "workflows: invalid count";
        foreach (var w in workflows)
            if (w is null || w.RunId == Guid.Empty || string.IsNullOrWhiteSpace(w.Title) || w.Title.Length > JobDraftParser.MaxTitle
                || string.IsNullOrWhiteSpace(w.Status) || w.Status.Length > 64 || w.TerminalJobIds is null
                || w.TerminalJobIds.Count > JobDraftParser.MaxDependencies || w.TerminalJobIds.Contains(Guid.Empty))
                return "workflows: invalid entry";
        return null;
    }

    /// <summary>L2-062: a job's client, when it has one, has an ID, a name of 1-64 characters and a known kind.</summary>
    private static string? CheckClient(JobClient? client) => client switch
    {
        null => null,
        { Id: var id } when id == Guid.Empty => "client: empty id",
        { Name: var name } when string.IsNullOrWhiteSpace(name) || name.Length > Clients.ClientTokenStore.MaxName => "client: name must be 1-64 characters",
        { Kind: var kind } when !Enum.IsDefined(kind) => "client: unknown kind",
        _ => null,
    };

    /// <summary>The most ranges one snapshot may replace (L2-019).</summary>
    public const int MaxCoveredRanges = 10_000;

    public AdmitResult Admit(IReadOnlyCollection<LedgerEvent> events)
    {
        var valid = new List<LedgerEvent>(events.Count);
        var rejected = 0;
        foreach (var e in events)
        {
            var problem = Check(e);
            if (problem is null) { valid.Add(e); continue; }
            rejected++;
            Refuse(e.Origin, e.Sequence, problem);
        }
        var stored = valid.Count == 0 ? 0 : store.AppendAll(valid);
        lock (_refused)
            if (_refused.Count > 0)
                foreach (var e in valid) _refused.Remove((e.Origin, e.Sequence));
        return new AdmitResult(stored, rejected);
    }
}

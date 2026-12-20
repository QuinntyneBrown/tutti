using Tutti.Node.Jobs;
using Tutti.Node.Mesh;

namespace Tutti.Node.Ledger;

public sealed record AdmitResult(int Stored, int Rejected);

/// <summary>
/// Checks ledger events from peers before they are stored (L2-046 AC3): the same rules as a local event,
/// including the draft rules of <c>POST /api/jobs</c> for <see cref="JobCreated"/>. Replication (044) admits
/// every received batch through here.
/// </summary>
public sealed class RemoteEventGate(LedgerStore store, MeshMetrics metrics, ILogger<RemoteEventGate> logger)
{
    public const string InvalidEvent = "invalid-event";

    /// <summary>Returns null for a valid event, or why it is not.</summary>
    public string? Check(LedgerEvent e)
    {
        if (e.JobId == Guid.Empty) return "jobId: empty";
        if (e.Origin == Guid.Empty) return "origin: empty";
        if (e.Sequence < 1) return "sequence: must be 1 or more";
        if (e.Timestamp <= 0) return "timestamp: must be positive";
        if (e is JobCreated created)
        {
            if (created.Draft is null) return "draft: missing";
            var validation = JobDraftParser.Validate(created.Draft);
            if (!validation.IsValid)
                return string.Join("; ", validation.Errors.Select(kv => $"{kv.Key}: {string.Join(" ", kv.Value)}"));
        }
        return null;
    }

    public AdmitResult Admit(IReadOnlyCollection<LedgerEvent> events)
    {
        var valid = new List<LedgerEvent>(events.Count);
        var rejected = 0;
        foreach (var e in events)
        {
            var problem = Check(e);
            if (problem is null) { valid.Add(e); continue; }
            rejected++;
            metrics.Rejected(InvalidEvent);
            logger.LogWarning("Rejected ledger event {Origin}/{Sequence} from a peer: {Problem}", e.Origin, e.Sequence, problem);
        }
        var stored = valid.Count == 0 ? 0 : store.AppendAll(valid);
        return new AdmitResult(stored, rejected);
    }
}

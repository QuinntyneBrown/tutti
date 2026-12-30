using System.Net;

namespace Tutti.Node.Mesh;

/// <summary>The message type byte of the envelope header (L2-011). Later slices add their types here.</summary>
public enum MeshMessageType : byte
{
    Announce = 1,
    Leave = 2,
    Ack = 3,
    PathCheck = 4,
    IssueReference = 5,
    EventsRequest = 10,
    TransferChunk = 11,
    Nack = 12,
    TransferComplete = 13,
    SecretRotation = 14,
    KeyRetired = 15,
    LedgerEvents = 16,
    SubscribeOutput = 30,
    UnsubscribeOutput = 31,
}

/// <summary>A typed message body. Equality is by value, including list contents.</summary>
public abstract record MeshMessage
{
    public abstract MeshMessageType Type { get; }
}

// A zero number asks the worker for its filing reference. No issue text crosses the mesh.
public sealed record IssueReference(Guid JobId, uint Number) : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.IssueReference;
}

public sealed record PathCheck(Guid Id, bool Reply) : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.PathCheck;
}

/// <summary>For one origin node, the highest contiguous ledger sequence number held (L2-017).</summary>
public readonly record struct DigestEntry(Guid Origin, long Sequence);

/// <summary>One echoed timestamp for clock-offset-free peer RTT estimation (L2-039 AC6).</summary>
public readonly record struct RttEcho(uint PeerPrefix, uint EchoSentAtMs, uint HoldMs);

/// <summary>Presence: everything L2-008 lists. The node ID is the envelope's sender.</summary>
public sealed record Announce(
    string NodeName,
    byte ProtocolVersion,
    IPEndPoint Endpoint,
    IReadOnlyList<string> Capabilities,
    int TotalSlots,
    int FreeSlots,
    bool Accepting,
    IReadOnlyList<Guid> RunningJobs,
    IReadOnlyList<DigestEntry> Digest,
    IReadOnlyList<uint>? HeardPrefixes = null,
    int? CpuPercent = null,
    uint? SentAtMs = null,
    IReadOnlyList<RttEcho>? RttEchoes = null) : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.Announce;

    public bool Equals(Announce? other) =>
        other is not null
        && NodeName == other.NodeName
        && ProtocolVersion == other.ProtocolVersion
        && Endpoint.Equals(other.Endpoint)
        && Capabilities.SequenceEqual(other.Capabilities)
        && TotalSlots == other.TotalSlots
        && FreeSlots == other.FreeSlots
        && Accepting == other.Accepting
        && RunningJobs.SequenceEqual(other.RunningJobs)
        && Digest.SequenceEqual(other.Digest)
        && (HeardPrefixes ?? []).SequenceEqual(other.HeardPrefixes ?? [])
        && CpuPercent == other.CpuPercent
        && SentAtMs == other.SentAtMs
        && (RttEchoes ?? []).SequenceEqual(other.RttEchoes ?? []);

    public override int GetHashCode() => HashCode.Combine(NodeName, Endpoint, TotalSlots, FreeSlots, Accepting, RunningJobs.Count, Digest.Count);
}

/// <summary>The sender is leaving the factory or shutting down (L2-009).</summary>
public sealed record Leave : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.Leave;
}

/// <summary>Acknowledges a directed message by its sequence number (L2-014).</summary>
public sealed record Ack(ulong AckedSequence) : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.Ack;
}

/// <summary>
/// A message for one peer that must be acknowledged (L2-014). <see cref="MessageId"/> is the same for every
/// attempt, and the receiver acts on each ID once.
/// </summary>
public abstract record DirectedMessage : MeshMessage
{
    public ulong MessageId { get; init; }
}

/// <summary>Asks a peer for the ledger events of one origin, inclusive (L2-017).</summary>
public sealed record EventsRequest(Guid Origin, long FromSeq, long ToSeq) : DirectedMessage
{
    public override MeshMessageType Type => MeshMessageType.EventsRequest;
}

/// <summary>
/// New ledger events, multicast as soon as they are written (L2-017). <see cref="Payload"/> is a ledger batch
/// (<c>LedgerBatch</c>); a batch too large for one datagram goes to each peer as a <see cref="TransferKind.LedgerBatch"/> transfer.
/// </summary>
public sealed record LedgerEvents(byte[] Payload) : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.LedgerEvents;

    public bool Equals(LedgerEvents? other) => other is not null && Payload.AsSpan().SequenceEqual(other.Payload);

    public override int GetHashCode() => Payload.Length;
}

/// <summary>What a transfer carries, so the receiver knows where to hand it (L2-015).</summary>
public enum TransferKind : byte { Prompt = 1, Result = 2, LedgerBatch = 3, Output = 4, ArtifactRequest = 5, ArtifactBlock = 6 }

/// <summary>One chunk of a transfer, with the whole transfer header so any chunk can open it (L2-015).</summary>
public sealed record TransferChunk(Guid TransferId, TransferKind Kind, int TotalLength, int ChunkCount, byte[] Sha256, int Index, byte[] Data) : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.TransferChunk;

    public bool Equals(TransferChunk? other) =>
        other is not null && TransferId == other.TransferId && Kind == other.Kind && TotalLength == other.TotalLength
        && ChunkCount == other.ChunkCount && Index == other.Index && Sha256.AsSpan().SequenceEqual(other.Sha256) && Data.AsSpan().SequenceEqual(other.Data);

    public override int GetHashCode() => HashCode.Combine(TransferId, Index);
}

/// <summary>Asks the sender for missing chunks, or for the whole transfer again (L2-015).</summary>
public sealed record Nack(Guid TransferId, bool Whole, IReadOnlyList<int> Missing) : DirectedMessage
{
    public override MeshMessageType Type => MeshMessageType.Nack;

    public bool Equals(Nack? other) =>
        other is not null && MessageId == other.MessageId && TransferId == other.TransferId && Whole == other.Whole && Missing.SequenceEqual(other.Missing);

    public override int GetHashCode() => HashCode.Combine(TransferId, Whole, Missing.Count);
}

/// <summary>The receiver rebuilt the payload and its hash matched (L2-015).</summary>
public sealed record TransferComplete(Guid TransferId) : DirectedMessage
{
    public override MeshMessageType Type => MeshMessageType.TransferComplete;
}

/// <summary>
/// Asks the peer running a job for its output (L2-038 AC1): a snapshot, then new lines, as
/// <see cref="TransferKind.Output"/> transfers. <see cref="Renew"/> only extends the lease of a live subscription.
/// </summary>
/// <summary>The new factory secret, sent under the old key (L2-007). The epoch decides between concurrent rotations.</summary>
public sealed record SecretRotation(byte[] NewSecret, long Epoch) : DirectedMessage
{
    public override MeshMessageType Type => MeshMessageType.SecretRotation;

    /// <summary>Never prints the secret.</summary>
    public override string ToString() => $"SecretRotation {{ Epoch = {Epoch} }}";
}

/// <summary>Sent under a retired key to a node still using it: the factory secret has changed (L2-007 AC3).</summary>
public sealed record KeyRetired : MeshMessage
{
    public override MeshMessageType Type => MeshMessageType.KeyRetired;
}

public sealed record SubscribeOutput(Guid Subscription, Guid JobId, bool Renew) : DirectedMessage
{
    public override MeshMessageType Type => MeshMessageType.SubscribeOutput;
}

/// <summary>Ends an output subscription: the browser closed the drawer.</summary>
public sealed record UnsubscribeOutput(Guid Subscription) : DirectedMessage
{
    public override MeshMessageType Type => MeshMessageType.UnsubscribeOutput;
}

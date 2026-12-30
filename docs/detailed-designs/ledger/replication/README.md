# Replicate ledger events

## Overview

Each ledger event this node writes is committed first, then multicast at once, so a job created on one node is in every online peer's ledger within 1 s (L2-020 AC1, L2-017). Events from peers pass the same checks as local ones (L2-046) and are stored idempotently, which raises the usual `jobs` and `job:<id>` scopes on the peer's event stream (L2-033 AC1).

- **ledger batch** — a JSON array of ledger events in the stored form (`LedgerJson`), the payload of both ways of sending
- **multicast path** — a `LedgerEvents` message (type 16) to the group, when the batch fits in one datagram
- **transfer path** — a `TransferKind.LedgerBatch` chunked transfer (L2-015) to each online or suspect peer, when it does not

## Description

- **Written before sent** — `LocalLedger.Record` raises `Recorded` after `AppendNext` has committed the event (L2-018). `LedgerReplicator` puts it in an unbounded outbox, so `Record` never waits on the network.
- **Outbox loop** — `LedgerReplicator`, a hosted service, sends each event from the outbox. With no current mesh (not a member, storage unhealthy), the event is not sent. Anti-entropy ([045](../../../issues/045-anti-entropy.md)) brings peers up to date from the `Announce` digest.
- **Multicast or transfer** — the replicator seals `LedgerEvents(LedgerBatch.ToBytes([e]))`. If sealing throws `MessageTooLargeException`, as it does for a long prompt, it starts a `LedgerBatch` transfer to each online or suspect peer in `PeerTable`, without awaiting them. Order does not matter, because a job's state is a pure function of its set of events (L2-016).
- **Receiving** — `PresenceService` hands every multicast message it does not handle itself to `MeshSession.RaiseBroadcastAsync`. The replicator listens there for `LedgerEvents`, and on each membership's `TransferService.Completed` for `LedgerBatch` transfers. `LedgerBatch.Parse` refuses anything that is not a list of known events, counting `mesh_rejected_total{reason="invalid-event"}`. Otherwise `RemoteEventGate.Admit` checks each event and stores the valid ones in one `AppendAll` transaction. `INSERT OR IGNORE` on (origin, seq) makes a repeated event a no-op.
- **Clock** — each accepted datagram has already merged its HLC timestamp (L2-016 AC3), so events written after a peer's event order after it.
- **Real-time** — `AppendAll` raises `JobChanged` for each job whose state changed, and `LedgerChangeFeed` publishes `jobs` and `job:<id>`, exactly as for a local change.
- **One run per job** — the claim protocol ([050](../../scheduling/claim-protocol/README.md)) decides which accepting node runs a replicated job; until 050, a node ran only the jobs it created.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-020`](../../../specs/L2.md#l2-020-submit-a-job) | [`L1-006`](../../../specs/L1.md#l1-006-job-submission-from-the-ui) | AC1: the job is visible on every online peer within 1 s. |
| [`L2-033`](../../../specs/L2.md#l2-033-real-time-event-stream) | [`L1-011`](../../../specs/L1.md#l1-011-real-time-ui-updates) | AC1: a peer's new job raises `data-changed` with `jobs` and `job:<id>` within 1 s. |
| [`L2-017`](../../../specs/L2.md#l2-017-anti-entropy-reconciliation) | [`L1-005`](../../../specs/L1.md#l1-005-replicated-job-ledger) | New events are multicast as soon as they are created (repair is 045). |
| [`L2-018`](../../../specs/L2.md#l2-018-local-durable-storage) | [`L1-005`](../../../specs/L1.md#l1-005-replicated-job-ledger) | An event is written to disk before it is multicast. |
| [`L2-046`](../../../specs/L2.md#l2-046-peer-input-hardening) | [`L1-014`](../../../specs/L1.md#l1-014-security) | Every event from a peer passes `RemoteEventGate`. |

## Diagrams

### System context

One node writes; every peer stores what it has not seen.

![System context — Replicate ledger events](diagrams/c4-context.png)

### Containers

The replicator sits between the ledger and the mesh.

![Containers — Replicate ledger events](diagrams/c4-container.png)

### Components

Recorded events go out; received batches come in through the gate.

![Components — Replicate ledger events](diagrams/c4-component.png)

### Classes

One message, one codec and one hosted service.

![Classes — Replicate ledger events](diagrams/class.png)

### A job reaches the peers

Commit, `202`, multicast or transfer, admit, `data-changed`.

![A job reaches the peers — Replicate ledger events](diagrams/sequence.png)

## Notes

- An event is sent once, so a lost multicast is repaired only by anti-entropy (045, L2-017 AC2). The `Announce` digest is still empty until then.
- Events are sent one per message. Batching several small events into one datagram is a later optimisation if heartbeats prove chatty.

## One-way group delivery (412)

Use the peer’s receipt of our group announcements to infer the outbound path. Incoming group traffic alone proves only the opposite direction. If a live peer lacks a recent receipt, send one additional directed copy of a small scheduling event to its announced endpoint. Use the existing envelope, origin and sequence and the normal admission gate. Suppress extra heartbeat traffic. Keep oversized transfers and historical repair independent. A lost direct copy still relies on digest repair.

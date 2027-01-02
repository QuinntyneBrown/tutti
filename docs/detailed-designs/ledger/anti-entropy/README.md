# Anti-entropy reconciliation

## Overview

New ledger events are multicast once ([replication](../replication/README.md)). A multicast can be lost, and a computer that was asleep misses everything sent meanwhile. Anti-entropy repairs both. Every announcement carries a digest of what its sender holds. A node that sees a peer ahead asks that peer for the missing range and receives the events as chunked transfers. Nodes therefore converge within a few announcement rounds, without anyone tracking who received what.

- **digest**: for each origin node, the highest sequence number held with no gap from 1
- **gap**: an origin for which a peer's digest is ahead of this node's, from this node's value plus 1 to the peer's

## Description

- **`LedgerStore.Digest()`** (`backend/src/Tutti.Node/Ledger/LedgerStore.cs`): for each origin, the end of the run of sequences that starts at 1, or 0 when sequence 1 is missing. It is computed in SQL from the `(origin, seq)` primary key and cached until the next insert or clear. **`Range(origin, from, to, limit)`** reads events in sequence order.
- **`LocalAnnouncement`** puts up to 20 digest entries in each `Announce` (24 bytes each), so the announcement still fits in one datagram. With more origins, each announcement starts where the last one stopped.
- **`AntiEntropy`** (`Ledger/AntiEntropy.cs`, a hosted service):
  - **On `Announce`**, which presence now also passes to the session's broadcast listeners: `Gaps(mine, theirs)` lists each origin where the peer is ahead. For each gap with no open request, it sends `EventsRequest(origin, from, to)` to that peer with `ReliableMessenger`. The request stays open for 5 s or until this node's digest reaches `to`. A request that ends empty may go to any peer that is ahead at the next announcement.
  - **On `EventsRequest`**: it reads at most 10,000 events with `Range`. `Split` cuts them into batches of at most 1000 events and at most 1 MiB of encoded `LedgerBatch` (L2-017 AC3). Each batch goes to the requester as a `LedgerBatch` transfer, one after another, without holding up the receive loop. It logs `Served {Count} events of {Origin} to {Peer} in {Batches} batches`. A requester that is still behind asks again for the rest.
  - **Received batches** take the replication path: `LedgerReplicator` admits each `LedgerBatch` transfer through `RemoteEventGate` (L2-046), and storing is idempotent.
- **Convergence**:
  - For an interior gap (AC4), B holds events 1 and 3. Its digest stops at 1. When A announces 3, B requests 2 through 3. The ledger inserts 2 and ignores the duplicate 3. The next digest reaches 3 and the next announcement clears the open request.
  - A lost multicast (AC2) is noticed at the next announcement round, within 2.25 s, and fetched within one round trip.
  - A node back from sleep (AC1) learns every gap from its first announcement round. Its requests run in parallel per origin.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-017`](../../../specs/L2.md#l2-017-anti-entropy-reconciliation) | [`L1-005`](../../../specs/L1.md#l1-005-replicated-job-ledger) | Each `Announce` carries a per-origin contiguous digest. A node that lacks events requests them with `EventsRequest` and receives them as chunked transfers of at most 1000 events. |

## Diagrams

### System context

Digests travel with announcements that are sent anyway, so reconciliation costs nothing when nodes agree.

![System context — Anti-entropy reconciliation](diagrams/c4-context.png)

### Components

Anti-entropy only asks and serves. Storing goes through the same gate as replication.

![Components — Anti-entropy reconciliation](diagrams/c4-component.png)

### Class structure

Gap finding and batch splitting are pure functions, tested without a network.

![Class structure — Anti-entropy reconciliation](diagrams/class.png)

### Filling a gap

One announcement shows the gap, and one request and its transfers close it.

![Filling a gap — Anti-entropy reconciliation](diagrams/sequence-reconcile.png)

## Recovery after interrupted batches (404)

Remember the last requested start and byte target for up to 128 peer and origin pairs in this mesh. On a repeated prefix lower the target to 16 KiB and then 4 KiB. A new prefix restores normal sizing. Never split one event. The existing request limit, backoff and per-pair exclusion remain in effect. Send each smaller batch sequentially and await its acknowledgement before the next. A transport acknowledgement alone cannot prove admission. Only the receiver’s contiguous digest demonstrates progress. Log range, byte count and elapsed time without job contents.

## Peer evidence (410, L2-017 AC6)

Retain the latest explicit digest entry about this origin for each reporting peer. A rotated digest omission says nothing about receipt. Bound memory to 128 peers, timestamp with local receipt time and clear with the mesh. Owner diagnostics return these observations and the local contiguous sequence separately from inbound requests. A report may regress after storage loss. It neither authorizes scheduling nor acknowledges a transfer.

## Refused events (553, L2-360)

A digest gives the highest sequence held without a gap, so an event that is never stored holds it back for good. Asking again from there has two effects: a peer answers with at most 10,000 events, so those further on never arrive, and it sends the same ones again with every retry.

- `RemoteEventGate.Refused` remembers the place of each refused event in memory for an hour. A restart clears it, and an update restarts the node. An event that an older version didn't know is therefore asked for again by the newer one.
- When the next event to ask for is a refused one, `LedgerStore.NextMissing` finds the first that is neither held nor refused. Without one, nothing is asked for.
- `LedgerBatch.Read` reads a batch event by event when it doesn't parse as a whole. Only the unknown ones are refused. The checks of [L2-046](../../../specs/L2.md#l2-046-peer-input-hardening) apply to the rest as before.
- The digest doesn't change, because other computers rely on it to know what this one holds.

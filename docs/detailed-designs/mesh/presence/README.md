# Presence announcements and peer liveness

## Overview

There is no server to ask who is in the factory, so each node says so itself. Every 2 s it multicasts an `Announce` with its name, endpoint, capabilities, load and running jobs. It listens for the same from its peers, and marks a peer `suspect`, then `offline`, when the announcements stop. This feature is the node's view of the factory: `GET /api/peers` and the `peers` scope over SSE, which the Computers strip (051) and scheduling (049, 050) build on.

- **member** — a node that holds a factory ID and secret (`CurrentFactory`). Only members announce or listen.
- **peer** — another member seen in the current factory. A node never lists itself.
- **status** — `online` while the last authenticated message is less than 7 s old, `suspect` from 7 s to 15 s, `offline` after that, or at once after `Leave`
- **jitter** — a random 0 to 250 ms added to or taken from each 2 s interval, so announcements from many nodes do not line up

## Description

- **`CurrentFactory`** (`backend/src/Tutti.Node/Factory/CurrentFactory.cs`) — holds the `FactoryMembership` (factory ID, name, secret) or nothing. `Set` and `Clear` raise `Changed`, and `WaitAsync` returns once there is a membership. Creating, joining and leaving a factory (038-041) will set it and persist it. Tests set it directly. The secret stays in memory here, and storing it is 038's job.
- **`LocalAnnouncement`** — builds this node's `Announce` from what the node knows now: its name (`CurrentNode`), protocol version 1, the transport's unicast endpoint, the capabilities (`NodeCapabilities.All`: `os:*`, `agent:*`, `tool:*` and `label:*`; see [Node settings API and capabilities](../../scheduling/node-settings/README.md)), total slots and free slots (`JobWorker.Slots` and `JobWorker.RunningCount`), accepting (from `NodeSettingsStore`), the running job IDs (`JobWorker.RunningJobIds`) and the ledger digest. The digest is empty until replication (044).
- **`PresenceService`** — a `BackgroundService`. It waits for a membership and for healthy storage (`NodeHealth.CanJoinMesh`, L2-018 AC3). Then it builds an `EnvelopeCodec` from `MeshKey.Derive(secret)`, a `MeshSender` and a `MeshInbox` with a `ReplayGuard` and the node's `LedgerClock`, and runs three loops until the membership changes:
  - **announce** — sends one `Announce` at once, then one every 2 s ± 250 ms, timed with `Task.Delay` on the injected `TimeProvider` and jittered with a seeded `Random` per node. The content is built fresh each time, so a change in free slots goes out with the next announcement (L2-008 AC4).
  - **receive** — `MeshInbox.RunAsync` with a handler that drops the node's own sender ID and any header whose factory ID is not the current one, then passes `Announce` to `PeerTable.Seen` and `Leave` to `PeerTable.Left`. A datagram from another factory never gets this far: its key is different, so it fails authentication (L2-008 AC3).
  - **liveness** — calls `PeerTable.Evaluate()` every 500 ms on the `TimeProvider` (L2-009 AC3).
  When the membership is cleared, the service sends `Leave` and stops the loops.
- **`PeerTable`** — one entry per node ID, under a lock. `Seen` stores the announcement, the sender's address and `LastSeen`, sets `online`, and publishes `peers` when anything visible changed, so a returning peer is `online` at once (L2-009 AC2). `Left` sets `offline` at once. `Evaluate` moves peers to `suspect` or `offline` by the age of `LastSeen`, and publishes `peers` once per call when any status changed. `Snapshot` returns the peers sorted by name, with `clockSkew` from `ReplayGuard.SkewedPeers`. A cleared membership empties the table.
- **`GET /api/peers`** — returns `Snapshot()` as JSON: `nodeId`, `name`, `status` (`online`, `suspect`, `offline`), `address`, `port`, `protocolVersion`, `capabilities`, `totalSlots`, `freeSlots`, `accepting`, `runningJobs`, `lastSeen`, `clockSkew`, `cpu` (0–100 or null) and `latencyMs` (whole-millisecond round-trip estimate or null). A node that is not in a factory returns an empty list.

## CPU and round-trip latency trailer (086, L2-039 AC6)

To populate the Computers panel without extra packets or clock-offset sensitivity, `Announce` appends an optional trailing extension after `HeardPrefixes` (older readers stop after the fields they know per L2-013):

1. `cpu` (1 byte): local CPU utilization `0..100` from `ICpuSampler`, or `255` when unknown.
2. `sentAtMs` (4 bytes, unsigned big-endian): sender's local clock milliseconds truncated to 32 bits.
3. `rttEchoes` (count `0..32`, each 12 bytes): `(peerPrefix: uint32, echoSentAtMs: uint32, holdMs: uint32)` recording the most recent `sentAtMs` heard from each peer and how long this node held it (`now - heardAt`) before sending. When a peer receives its own prefix echoed back, it computes `rtt = (now - echoSentAtMs) - holdMs` (clamped to `>= 0` and reasonable LAN bounds), eliminating clock skew between computers. If the trailer would overflow the 1200-byte datagram limit, echoes are trimmed or omitted first.

The presence service observes committed running jobs during the current membership. The Computers panel and diagnostics use a display snapshot. When announcements age past seven seconds, a newer heartbeat for a known worker supplies the job IDs and observation time. The display omits stale CPU and latency. Scheduling, routing and lease recovery continue to use the announcement snapshot. Leave blocks fallback until the next authenticated announcement.

The recovery monitor checks the announcement snapshot for an offline path with a live run. In that case it renews membership on its existing retry schedule even when another peer is reachable. A silent idle peer does not cause repeated network changes.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-008`](../../../specs/L2.md#l2-008-multicast-presence-announcements) | [`L1-003`](../../../specs/L1.md#l1-003-peer-discovery-and-presence) | Each member multicasts an `Announce` every 2 s ± 250 ms with its identity, endpoint, capabilities, slots, accepting state, running jobs and digest. Peers in the same factory list each other within 5 s, and peers from another factory are ignored. |
| [`L2-009`](../../../specs/L2.md#l2-009-peer-liveness) | [`L1-003`](../../../specs/L1.md#l1-003-peer-discovery-and-presence) | A peer is `online` below 7 s since its last message, `suspect` to 15 s, then `offline`, or `offline` at once on `Leave`. Every change is published as the `peers` scope, and time comes from the injected `TimeProvider`. |

## Diagrams

A heartbeat can restore the displayed Running state while discovery recovers independently.

![Worker heartbeat and discovery](diagrams/sequence-heartbeat.png)

### System context

Every member announces to the group and listens to it.

![System context — Presence announcements and peer liveness](diagrams/c4-context.png)

### Components

The presence service joins the factory membership, the mesh pipeline from 029-031 and the peer table.

![Components — Presence announcements and peer liveness](diagrams/c4-component.png)

### Class structure

The peer table holds one `Peer` record per node, replaced whole on each change.

![Class structure — Presence announcements and peer liveness](diagrams/class.png)

### Two nodes find each other

The first `Announce` goes out as soon as the node joins, so peers see it well inside 5 s.

![Two nodes find each other — Presence announcements and peer liveness](diagrams/sequence-discover.png)

### A peer goes quiet

Liveness depends only on the injected clock, so tests move time forward instead of waiting.

![A peer goes quiet — Presence announcements and peer liveness](diagrams/sequence-liveness.png)

## One-way multicast (186, L2-008 AC5)

![Direct presence reply](reciprocal.png)

Each membership remembers authenticated group senders for five seconds. Multicast announcements append a bounded list of their 32-bit ID prefixes after the reserved extension count. This optional hint suppresses redundant replies on healthy links. A prefix never identifies a peer or establishes liveness. Older readers ignore the extension. If the datagram would overflow, omit the hint. A missing hint requests a reply, including for older senders.

On a group announcement missing our prefix, send a fresh authenticated announcement to its observed source address and port at most once per sender per second. Only the group socket triggers replies. Direct packets use normal presence and digest processing, so the same expiry, membership and replay checks apply. No multicast means no continuing exchange.

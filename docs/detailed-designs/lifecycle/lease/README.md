# Lease, heartbeat and requeue

## Overview

A computer can be unplugged, put to sleep or cut off in the middle of a job. Heartbeats continue every five seconds. Remote lease expiry defaults to off, so a temporary partition can leave a job Running until its worker returns. With expiry enabled, the elected observer can recover a silent run. If the lost computer comes back, it stops the run it no longer owns and keeps no result.

- **heartbeat** — a `JobHeartbeat { node }` ledger event, written every 5 s by the node running the job
- **lease** — the configured interval from the most recent claim, start, heartbeat or announcement listing this job; after that the lease has expired
- **requeuer** — the online member with the lowest node ID, the only one that acts on an expired lease
- **superseded run** — a run still going on a node whose ledger no longer gives the job to it

## Description

- **Heartbeats** — `JobWorker.RunAsync` starts `HeartbeatAsync` at once, so a long clone keeps the lease too. Every `HeartbeatEvery` (5 s, on the node's `TimeProvider`) it writes `JobHeartbeat` while the job is `Running` on this node. The reducer sets `lastHeartbeatAt`; `JobClaimed` and `JobStarted` set it too. Heartbeats replicate like every event and are hidden from the drawer's history.
- **`LeaseMonitor`** (`backend/src/Tutti.Node/Scheduling/LeaseMonitor.cs`) — a hosted service that reads `Tutti:Lease:TimeoutSeconds` once at startup. Missing or zero disables the loop. Invalid or negative input logs a warning and leaves it disabled. A positive integer enables a check every second. Every observer uses its own configuration, so deployments set the same value on all members. It does nothing outside a factory (start-up recovery, [057](../../../issues/057-startup-recovery.md), covers a single node's own runs) or when an online peer in `PeerTable` has a lower node ID (L2-025 AC3). An authenticated announcement listing the job also keeps it alive for the configured interval from local receipt. In a factory with at least two known peers, the observer needs a reachable online peer other than the runner. An empty peer table cannot establish that the observer belongs to a pair. After an outage the observer waits five seconds for replication before acting. A two-computer factory can still recover a sleeping peer. If both other computers disappear together, recovery waits for one to reconnect. For each eligible expired run (L2-025 AC5–6):
  - attempts remain (`attemptCount + 1 < maxAttempts`) — `JobRequeued { node, reason: "lease-expired", consumesAttempt: true }`: the job is `Queued` with `attemptCount` incremented, and the [claim protocol](../../scheduling/claim-protocol/README.md) gives it to another eligible node (AC1);
  - last attempt — `JobCompleted { node, outcome: Failed, summary: "Lease expired - node <name> stopped responding" }`, the name from `PeerTable`, or `computer <8 chars>` (AC2).
- **Delayed delivery after success** (L2-025 AC11) — `RemoteEventGate` admits each peer batch to `LedgerStore`, which deduplicates by origin and sequence and replays events in ledger order. If worker sequence 4 (success) arrives before 3 (heartbeat), replay places 3 before 4 and restores the historical heartbeat time. Sequence 5 (heartbeat) stays in history but the terminal guard ignores it. A repeat of 3 adds nothing.
- **Concurrent jobs** (L2-025 AC10) — Apply the expiry sequence separately to each running job. Match its ID against the runner’s announced list after checking its own heartbeat. If only A is listed, skip A and continue checking B against the same snapshot. Requeueing B leaves A’s attempt count untouched.
- **Expiry warning** (AC8) — After recording either outcome, log the ages from the same check time and snapshot that determined expiry. Use the ledger heartbeat and the runner’s announcement receipt time from `PeerTable.Snapshot()`. Report whether the announcement listed this job so a recent unrelated announcement is distinguishable from a lease renewal. Use null for missing evidence or an incompatible protocol version because even a rejected datagram can set the peer’s last seen time. No extra network calls or timers are needed.
- **Exactly once** — both events name the stale node and apply only while the job is `Running` on it, so the job changes state once. Only the lowest-ID member writes, so one `JobRequeued` is written factory-wide; if two members ever disagree about who is lowest, the reducer applies the first event in HLC order and ignores the other.
- **Superseded run** (AC4) — when the stale node reconnects, anti-entropy ([045](../../../issues/045-anti-entropy.md)) brings it the requeue, and `LedgerStore.JobChanged` fires. `JobWorker.OnJobChanged` sees a job it is running that the ledger no longer gives to it (not `Running`, or `Running` on another node) and calls `StopSuperseded`: the run is marked stopping with no event to record and its token is cancelled, so `ProcessRunner` stops the agent's process tree (graceful, then forced after 5 s). `Complete` also checks that the run is still this node's before it writes `JobCompleted`, so a result that races the requeue is dropped, not written.
- **Own completion** — a run that writes its own `JobCompleted`, `JobCancelled` or `JobRequeued` is marked completing or stopping first, so its own state change never looks like a superseded run.
- **Out of scope** — a run kept by both sides of a partition (`JobSuperseded`, L2-023 AC4) is slice [065](../../../issues/065-partition-tolerance.md).

### A live node with a hung agent

The lease watches the node, not the agent. See [Hung agents](../../agents/job-worker/README.md#hung-agents) for the watch on the agent itself.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-025`](../../../specs/L2.md#l2-025-lease-and-job-heartbeat) | [`L1-009`](../../../specs/L1.md#l1-009-job-lifecycle-control-and-recovery) | AC12–13: automatic expiry is opt-in with a configurable silence interval. AC1: an unplugged node's job returns to `Queued` with `attemptCount` incremented after the configured interval and another node claims it. AC2: on the last attempt it fails with "Lease expired - node <name> stopped responding". AC3: exactly one `JobRequeued` factory-wide. AC4: the returning node stops its agent within 5 s and throws away its result. AC8. Given a lease expiry, when the observer requeues or fails the job, then its warning includes the job, runner, action, heartbeat age and latest runner announcement age in milliseconds, indicating whether the announcement listed the job. Missing announcement evidence has a null age. |

### Late heartbeat on reconnect (L2-025 AC7)

The isolated worker can write a heartbeat with a ledger timestamp later than the final failure. Replication retains that event. During ordered replay, the terminal state guard in `JobReducer` leaves the failure unchanged. Earlier heartbeats can fill in history before expiry, so compare the final update timestamp with the failure and check that the last accepted heartbeat precedes it.

```mermaid
sequenceDiagram
    participant B as Isolated worker
    participant A as Connected observers
    A->>A: Fail last attempt on lease expiry
    B->>B: Record a later heartbeat
    B->>A: Replicate heartbeat after reconnect
    A->>A: Keep failure and attempt count
    A->>B: Replicate failure
    B->>B: Stop run and retain failure
```

### Interrupted catch-up (L2-025 AC9)

Each authenticated announcement carries forward the start of continuous contact only if the prior peer was online, reachable and fresh. Keep this timestamp local to the peer snapshot. When it postdates the monitor’s first observation, restart the five-second wait at the current check. This preserves the existing checks for clock skew, leadership and worker liveness.

```mermaid
sequenceDiagram
    participant P as Peer
    participant T as PeerTable
    participant M as LeaseMonitor
    P->>T: Reconnect
    M->>T: Observe contact at 0 s
    P->>T: Leave and reannounce before check at 4 s
    M->>T: Observe new contact at 4 s
    M->>M: Keep running at 8 s
    M->>M: Requeue once at 9 s if still silent
```

## Diagrams

### Class structure

The worker heartbeats and drops superseded runs; the monitor expires leases.

![Class structure — Lease, heartbeat and requeue](diagrams/class.png)

### A node vanishes mid-run

One member hands the job back; the lost node stops when it hears.

![A node vanishes mid-run — Lease, heartbeat and requeue](diagrams/sequence-expiry.png)

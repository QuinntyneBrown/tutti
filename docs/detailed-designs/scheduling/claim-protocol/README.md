# Claim protocol

## Overview

Every accepting computer in a factory sees every queued job (L2-020). Without a rule, all of them would start the same job. The claim protocol spreads queued jobs over the eligible nodes by priority and age, and makes sure each job runs on exactly one node. Its messages are ordinary ledger events, so they replicate like every other event and are stored with the job's history.

- **intent** — a `JobClaimIntent { node }` ledger event: "I want to run this job"
- **claim window** — 300 ms after a node writes its intent, during which it collects the other intents for the job
- **winner** — among the intents for the job, the one with the lowest (HLC timestamp, node ID)
- **rival intent** — another node's intent for the job, sent since the job was last queued and less than 1 s old
- **isolated** — no peer is online or suspect, so there is nobody to race

## Description

- **Picking** — `JobWorker.PickNext` lists the queued jobs this node is eligible for (accepting, nothing `Missing` from [Eligibility](../eligibility/README.md), an installed agent), orders them by priority (high first), then `JobCreated` timestamp, then job ID, and takes the first with no rival intent. A rival intent already sorts before any intent this node could write now, because the receiving node's HLC has merged it (L2-016 AC3), so the node leaves that job to its rival and picks the next one.
- **Slots** — an open claim window holds a slot. The worker sends intents only while `RunningCount + ClaimingCount < slots` (L2-024 AC2), and only while accepting (L2-024 AC1). A node that lacks a capability, never sends an intent (L2-024 AC3, L2-022 AC1).
- **Intent** — `LocalLedger.Record(JobClaimIntent)` commits the intent and `LedgerReplicator` multicasts it at once ([Replicate ledger events](../../ledger/replication/README.md)). Intents do not change the job's state; the reducer ignores them.
- **Window** — after `ClaimWindow` (300 ms, on the node's `TimeProvider`) the node reads the job's intents from `LedgerStore.EventsFor`, keeping those written after the job's last state change (`UpdatedTimestamp`, so a requeued job starts a new round) and no more than `StaleIntent` (1 s) older than its own. If the job is still `Queued`, the node is still accepting, and its own intent sorts first, it writes `JobClaimed` and starts the run. Every node that saw the same intents picks the same winner.
- **Withdrawing** — a node that lost writes nothing: its intent simply stops counting once the job is `Running`, and goes stale after 1 s. It counts `job_claim_conflicts_total` ([Health and metrics](../../observability/health-and-metrics/README.md)) and wakes its loop to pick another job.
- **Commit** — `JobClaimed` is the commit. It replicates as a ledger event; the issue's separate `ClaimCommit` over reliable messages is not needed, because peers learn of the claim from the event and anti-entropy ([045](../../../issues/045-anti-entropy.md)) repairs a lost datagram. The reducer applies `JobClaimed` only to a `Queued` job, so the first claim in HLC order wins on every node.
- **Isolated mode** — with no online or suspect peer in `PeerTable`, the node writes `JobClaimed` at once, with no intent and no window. A node outside any factory, and a single member, run jobs exactly as before.
- **Liveness** — an intent from a node that vanished during its window goes stale after 1 s, so another node can claim the job.
- **Spread** — when several idle nodes pick the same job at once, one wins each round and the losers move on, skipping jobs with rival intents, so 4 single-slot nodes are all busy after at most 4 windows (L2-023 AC2).
- **Out of scope** — a partition in which both sides claim the same job (L2-023 AC4) is slice [065](../../../issues/065-partition-tolerance.md).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-023`](../../../specs/L2.md#l2-023-claim-protocol) | [`L1-007`](../../../specs/L1.md#l1-007-distributed-scheduling-and-claiming) | AC1: one job and 5 eligible nodes, exactly one runs it. AC2: 20 jobs and 4 single-slot nodes, 4 running within 2 s on different nodes. AC3: high priority first. |
| [`L2-024`](../../../specs/L2.md#l2-024-node-accepting-controls) | [`L1-007`](../../../specs/L1.md#l1-007-distributed-scheduling-and-claiming) | AC2: never more runs than slots. AC3: claim eligible jobs. |
| [`L2-022`](../../../specs/L2.md#l2-022-capability-matching) | [`L1-007`](../../../specs/L1.md#l1-007-distributed-scheduling-and-claiming) | AC1: only the node with the required capability sends an intent. |

## Diagrams

### System context

The node races its peers for queued jobs through the ledger.

![System context — Claim protocol](diagrams/c4-context.png)

### Class structure

The worker owns the protocol; the ledger carries it.

![Class structure — Claim protocol](diagrams/class.png)

### Two nodes claim one job

Both write an intent; after the window both pick the same winner.

![Two nodes claim one job — Claim protocol](diagrams/sequence-claim.png)

## Orphan intent wake-up (406)

At candidate selection, track the latest unexpired competing intent written since readiness. Schedule the earliest reconsideration across those expiries, retry deadlines and claim staggers. Wait one extra millisecond because the winner includes the boundary and ledger time has millisecond resolution. Re-evaluate all gates on wake. The existing one-second idle scan remains a fallback. Capture local readiness and intent timestamps at debug level without payloads.

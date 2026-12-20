# Partition tolerance

## Overview

A switch fails, a laptop moves to another Wi-Fi network, or a firewall rule changes. The factory splits into groups that cannot reach each other. Tutti keeps working on every side: each node takes submissions, runs what it holds and claims among the peers it can still reach. When the network heals, anti-entropy merges the ledgers. Every node applies the same events in the same order, so every node reaches the same state without a coordinator. The one conflict that matters is the same job claimed on both sides. The first claim wins everywhere, and the losing run is stopped and recorded.

- **partition**: two or more groups of nodes that cannot reach each other while each still works
- **claim conflict**: one job claimed by a node on each side of a partition
- **losing run**: the run whose `JobClaimed` sorts after the other in (HLC timestamp, origin, sequence)

## Description

- **While partitioned**, nothing special happens, which is the point:
  - Submissions answer `202` locally (L2-043 AC2).
  - A node with no peer online claims at once, without a claim window (L2-023).
  - The claim protocol runs among the peers each side can reach.
- **Healing**: announcements carry digests again, so anti-entropy ([anti-entropy](../../ledger/anti-entropy/README.md)) fetches each side's events within one or two announcement rounds (L2-043 AC1).
- **Deterministic merge** (`JobReducer`):
  - Events apply in `EventOrder`. `JobClaimed` applies only to a `Queued` job, so the claim that sorts first is kept on every node.
  - The other claim, and the `JobStarted`, `JobHeartbeat` and `JobCompleted` of its run, no longer match the running node, so they are ignored.
  - Nothing new is written to decide the conflict.
- **Stopping the losing run** (`JobWorker.OnJobChanged`, which since slice 056 stops a run the ledger no longer gives to this node):
  - When the job is still `Running` but on another node, the worker cancels the agent and discards its result.
  - It records `JobSuperseded { Node = this node, By = the kept node }` (L2-023 AC4). The change arrives with the merged events, so the agent stops within 5 s of healing.
  - When the job was requeued or has finished instead, the run is dropped without an event, as before (L2-025 AC4).
- **`JobSuperseded` with a `Node`** records a stopped run, and the reducer leaves the job unchanged. Without a `Node`, it keeps its meaning from deduplication: the job duplicates job `By` (L2-021).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-043`](../../../specs/L2.md#l2-043-partition-tolerance) | [`L1-016`](../../../specs/L1.md#l1-016-network-resilience) | While cut off, a node keeps accepting submissions, running its jobs and claiming among reachable peers. On healing, ledgers merge through anti-entropy and claim conflicts resolve by L2-023 AC4. |
| [`L2-023`](../../../specs/L2.md#l2-023-claim-protocol) | [`L1-007`](../../../specs/L1.md#l1-007-distributed-scheduling-and-claiming) | AC4: after a partition in which both sides claimed a job, the claim that sorts first is kept, and the other node stops its agent within 5 s and records `JobSuperseded`. |
| [`L2-057`](../../../specs/L2.md#l2-057-test-seams) | [`L1-019`](../../../specs/L1.md#l1-019-testability) | AC2: after `SimulatedNetwork.Heal`, every node reaches identical state in under 5 s of real time. |

## Diagrams

### System context

Each side of a partition serves its users on its own and merges afterwards.

![System context — Partition tolerance](diagrams/c4-context.png)

### Components

No component decides the conflict: the reducer's ordering does, the same way on every node.

![Components — Partition tolerance](diagrams/c4-component.png)

### Class structure

One event type records both kinds of superseding, told apart by whether it names a node.

![Class structure — Partition tolerance](diagrams/class.png)

### Healing a claim conflict

The node whose claim sorts later stops its own run once it learns of the earlier claim.

![Healing a claim conflict — Partition tolerance](diagrams/sequence-heal.png)

# Packet-loss tolerance

## Overview

Office Wi-Fi drops datagrams, sometimes many. The ledger already tolerates loss: a missed multicast is fetched at the next announcement through anti-entropy. Claiming cannot wait that long. A node decides a claim after a 300 ms window, so a lost `JobClaimIntent` lets two nodes each believe they won and run the same job at once. A soak test of eight nodes at 20 % loss found exactly that: 31 runs for 25 jobs. Claim events are now sent three times inside the window, and the soak shows one run per job.

- **soak**: a long simulated run with many nodes, loss and submissions, checking convergence and that no job runs twice at once
- **claim event**: `JobClaimIntent` or `JobClaimed`

## Description

- **`LedgerReplicator`** (`backend/src/Tutti.Node/Ledger/LedgerReplication.cs`):
  - Every new event is multicast once, as before.
  - A claim event is sent `ClaimCopies = 3` times, `RepeatEvery = 60 ms` apart, so every copy arrives within the 300 ms claim window. Each copy is sealed afresh, so the replay guard accepts it, and storing ignores copies already held.
  - At 20 % independent loss, one direction misses all three copies with probability 0.8 %, against 20 % for one copy.
- **What still slips through** is a claim conflict like one after a partition. The reducer keeps the claim that sorts first, and the other node stops its run and records `JobSuperseded` (L2-023 AC4, [partitions](../partitions/README.md)).
- **Everything else** relies on anti-entropy ([anti-entropy](../../ledger/anti-entropy/README.md)). The soak shows the last job reaching identical state on all eight nodes 14-19 s after the last submission, under the 30 s the requirement allows.
- **`PacketLossConvergenceTests`** (`backend/tests/Tutti.Acceptance`):
  - The network has eight nodes, four of which accept work. Each run takes 300 ms of node time, and a shared counter records any job running on two nodes at once.
  - The network starts dropping 20 % of datagrams before the jobs are submitted, from random nodes through `POST /api/jobs`.
  - `npm test` runs a 25-job sample. `TUTTI_LONG=1` runs the full 100, and `TUTTI_SEED` picks another loss pattern.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-045`](../../../specs/L2.md#l2-045-packet-loss-tolerance) | [`L1-016`](../../../specs/L1.md#l1-016-network-resilience) | Factory state converges under sustained packet loss: 8 nodes at 20 % loss reach identical job state within 30 s of 100 submissions, and no job is run by two nodes at once. |

## Diagrams

### System context

Every node sends to every other over the same lossy LAN.

![System context — Packet-loss tolerance](diagrams/c4-context.png)

### Components

Only the claim path changed. The rest of the ledger already repairs itself.

![Components — Packet-loss tolerance](diagrams/c4-component.png)

### Class structure

Two constants in the replicator and a seeded soak test.

![Class structure — Packet-loss tolerance](diagrams/class.png)

### A claim under loss

With three copies each, both nodes hold both intents when the window closes, so they agree on the winner.

![A claim under loss — Packet-loss tolerance](diagrams/sequence-claim.png)

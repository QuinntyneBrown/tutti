# Ledger retention

## Overview

The ledger only grows. A job that ran for an hour leaves a creation event, claims, a start, hundreds of heartbeats and an outcome, and every node keeps all of them forever. Retention replaces each finished job's events, once they are older than the retention period, with one `JobSnapshot` event holding the job's final state. Each node compacts on its own from the same events, so every node writes the same snapshot. Anti-entropy treats the replaced sequence numbers as held, so nodes converge without asking for events that no longer exist.

- **retention period**: the node setting `retentionDays`, 1 to 365, default 30
- **snapshot**: a `JobSnapshot` event holding a job's final `JobState` and the ranges of (origin, sequence) it replaces. It stands where the job's `JobCreated` stood, with the same origin and sequence
- **covered range**: a range of one origin's sequence numbers replaced by a snapshot, recorded in `ledger_covered`

## Description

- **`JobSnapshot`** (`backend/src/Tutti.Node/Ledger/LedgerEvents.cs`):
  - `State` is the job's projected state.
  - `Covers` lists every other event of the job as ranges of `SequenceRange(Origin, From, To)`.
  - The reducer takes `State` as the job's state. `RemoteEventGate` accepts a snapshot only when its state names the same job, is finished, and its ranges are well formed (at most 10,000).
- **`LedgerStore.Compact(jobId)`**, in one transaction:
  - It reads the job's events and builds the snapshot. The timestamp is the latest event's, so every node builds the same bytes from the same events.
  - It then applies the snapshot as if a peer had sent it.
- **Applying a snapshot** (`Insert`):
  - Deletes the job's events that the snapshot replaces, including the `JobCreated` it stands for.
  - Stores the snapshot and its ranges in `ledger_covered (origin, from_seq, to_seq, snap_origin, snap_seq)`.
  - An event whose (origin, sequence) is covered is ignored from then on, so a late copy cannot bring an old event back.
  - A snapshot whose place already holds a snapshot is ignored.
- **`LedgerStore.CompactionCandidates(cutoff)`**: jobs that are `Succeeded`, `Failed` or `Cancelled`, last changed before the cutoff, and not yet compacted.
- **`LedgerCompaction`** (`Ledger/LedgerCompaction.cs`, a hosted service):
  - It runs a minute after start-up, then hourly.
  - The cutoff is now minus `retentionDays`.
  - It logs `Compacted {Count} jobs that ended more than {Days} days ago`.
- **Anti-entropy** ([anti-entropy](../anti-entropy/README.md)):
  - `Digest()` counts covered ranges as held, so replaced sequences are not requested.
  - `Range(origin, from, to)` returns the events held in the range and the snapshots that cover any part of it. A node that missed the job entirely therefore receives its snapshot and records its ranges, and its digest catches up.
- **Sequence numbers**: `AppendNext` and the leave floor (L2-006) also count covered ranges, so a node never reuses a sequence number its snapshot replaced.
- **Setting**: `retentionDays` is read by `GET /api/node/settings` and set by `PUT /api/node/settings`. A value outside 1 to 365 is a `400` naming `retentionDays`.

### Dropped heartbeats

Compaction adds the sequences of dropped heartbeats to `JobSnapshot.Covers`. See [Heartbeats of long jobs](../job-state/README.md#heartbeats-of-long-jobs).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-019`](../../../specs/L2.md#l2-019-ledger-retention) | [`L1-005`](../../../specs/L1.md#l1-005-replicated-job-ledger) | Terminal jobs older than the retention period (default 30 days, configurable from 1 to 365) are compacted into one snapshot event per job. |

## Diagrams

### System context

The owner chooses how long finished jobs keep their full history. Nodes agree on snapshots without coordinating.

![System context — Ledger retention](diagrams/c4-context.png)

### Components

Compaction lives in the store, so peers' snapshots and local ones go through the same code.

![Components — Ledger retention](diagrams/c4-component.png)

### Class structure

A snapshot is an ordinary ledger event carrying a state and the ranges it replaces.

![Class structure — Ledger retention](diagrams/class.png)

### Compacting and converging

A node that slept through the job learns of it from the snapshot alone.

![Compacting and converging — Ledger retention](diagrams/sequence-compact.png)

# Ledger events and deterministic job state

## Overview

A Tutti factory has no central database: every node keeps its own copy of the job ledger and must compute the same state for every job, whatever order the events arrived in. This feature defines the ledger's event types, a total order on them, a pure reducer from a job's events to its state, and the SQLite store that keeps the events durably and a jobs read model rebuilt from them.

- **ledger event** — one append-only record about one job, identified factory-wide by (origin, sequence)
- **origin** — the node that wrote the event; its sequence numbers start at 1 and have no gaps
- **HLC timestamp** — a 64-bit hybrid-logical-clock value: Unix milliseconds in the high 48 bits, a counter in the low 16
- **ledger order** — events sorted by (HLC timestamp, origin node ID, sequence number), the same on every node
- **read model** — the `jobs` table: one row per job holding its reduced state, for queries

## Description

- **Events** (`backend/src/Tutti.Node/Ledger/LedgerEvents.cs`) — `LedgerEvent` carries `JobId`, `Origin`, `Sequence` and `Timestamp`; subtypes `JobCreated` (draft, optional `RetryOf`), `JobClaimIntent`, `JobClaimed`, `JobStarted`, `JobHeartbeat`, `JobCompleted` (outcome, summary, exit code, branch, head commit), `JobCancelRequested`, `JobCancelled`, `JobRequeued` (`ConsumesAttempt`) and `JobSuperseded` (`By`). They serialize as JSON with a `type` discriminator (`LedgerJson.Options`).
- **Run-scoped events** — `JobStarted`, `JobHeartbeat`, `JobCompleted` and `JobRequeued` name the node whose run they concern, and apply only while the job is `Running` on that node. An expired-lease requeue written by another node therefore still applies, and a stale result from a node that lost its run is ignored (L2-025 AC4).
- **`JobReducer`** — `Reduce(events)` drops duplicates by (origin, sequence), sorts with `EventOrder` and folds `Apply`. `JobCreated` starts the job `Blocked` (with dependencies) or `Queued`; `JobClaimed` moves `Queued` to `Running`; `JobCompleted` ends it `Succeeded` or `Failed`; `JobCancelRequested` cancels a `Blocked` or `Queued` job at once and flags a `Running` one; `JobRequeued` returns a run to `Queued` (or `Cancelled` if a cancel was requested); `JobSuperseded` cancels the duplicate. Once a job is terminal, every later event leaves its state unchanged but stays in the ledger for audit.
- **Attempts** — `AttemptCount` counts attempts used up: a `Failed` completion or a `JobRequeued` with `ConsumesAttempt` adds one. The running attempt is `AttemptCount + 1`, so a job on attempt 1 of 3 that is requeued shows `attemptCount: 1` (L2-026 AC1).
- **`LedgerClock`** — issues strictly increasing HLC timestamps from the injected `TimeProvider`, and is moved past the ledger's highest timestamp on first use after a restart. Merging remote timestamps comes with the HLC slice (030).
- **`LedgerStore`** — SQLite tables `ledger_events` (primary key `(origin, seq)`, index by `job_id`) and `jobs` (status, priority, title, node, timestamps and the state as JSON). `AppendAll` inserts new events with `INSERT OR IGNORE` and recomputes each touched job in the same transaction, then raises `JobChanged`. `AppendNext` takes the origin's next sequence inside the write transaction, so sequences have no gaps and a restart never reuses one. `RebuildReadModel` recomputes every job.
- **`LocalLedger`** — `Record(event)` stamps an event with this node's ID, its next sequence and a clock timestamp, and stores it durably before returning.

### Heartbeats of long jobs

`LedgerStore.Project` replays all events of a job for each new one. With 17,280 heartbeats that took 49 ms every 5 s, for each running job and on every node ([L2-283](../../../specs/L2.md#l2-283-heartbeats-of-long-jobs-stay-cheap)). Only the newest heartbeat matters, for the lease, so the older ones are dropped instead of adding a second, incremental projection.

| `npm run bench` (`heartbeats.json`) | Before | After |
| --- | --- | --- |
| Next heartbeat at 100, median | 2.3 ms | 1.4 ms |
| Next heartbeat at 17,280, median | 49 ms | 1.3 ms |
| Ratio | 21 | 1.0 |
| Reading the clock and digest at start-up | 36 ms | 2 ms |

Measured on a 4-core Linux container. The first heartbeat after an upgrade drops a day of old ones at once, which took 1.2 s.

- Past 60 heartbeats of a job from one computer, the oldest go until 30 are left. One with `sleptMs` stays, because it adds to the job's state.
- Their sequences go into `ledger_covered` as a range with `beat_job`, `beat_node` and `beat_hlc`, the first dropped heartbeat. The digest, duplicate checks and sequence numbers already honour that table. Ranges merge across jobs, so only real events separate them.
- For a peer that asks for them, `Range` makes a heartbeat for each sequence from those three fields. Older versions expect no gaps, and an old heartbeat changes no job.
- A snapshot covers the dropped ranges between its job's events, including those of jobs that ran beside it. A job's own dropped heartbeats always lie there, so no range outlives compaction of the jobs around it. Two nodes can now build snapshots of a long job that cover different sequences. The state in them is the same, the first one stored stays, and anti-entropy closes the rest.

![Old heartbeats are dropped](diagrams/sequence-heartbeats.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-016`](../../../../docs/specs/L2.md#l2-016-ledger-events-and-deterministic-job-state) | [`L1-005`](../../../../docs/specs/L1.md#l1-005-replicated-job-ledger) | The ledger is a set of events: `JobCreated`, `JobClaimIntent`, `JobClaimed`, `JobStarted`, `JobHeartbeat`, `JobCompleted`, `JobCancelRequested`, `JobCancelled`, `JobRequeued` and `JobSuperseded`. Each event has an origin node ID, a per-origin sequence number (starting at 1, with no gaps) and a hybrid-logical-clock timestamp. A job's state is a pure function of its events, applied in order of (HLC timestamp, origin node ID, sequence number). |
| [L2-283](../../../specs/L2.md#l2-283-heartbeats-of-long-jobs-stay-cheap) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Old heartbeats are dropped and count as held, so a day-long job costs no more than a short one. |

## Diagrams

### System context

Each node keeps its own ledger; peers exchange events later through the mesh.

![System context — Ledger events and deterministic job state](diagrams/c4-context.png)

### Containers

The ledger lives in the node's SQLite database next to its identity.

![Containers — Ledger events and deterministic job state](diagrams/c4-container.png)

### Components

`LocalLedger` stamps local events; `LedgerStore` stores any event and reprojects its job.

![Components — Ledger events and deterministic job state](diagrams/c4-component.png)

### Class structure

Event subtypes share the identity header; the reducer turns them into a `JobState`.

![Class structure — Ledger events and deterministic job state](diagrams/class.png)

### Record a local event

The sequence number is taken and the event committed in one transaction, before the caller continues.

![Record a local event — Ledger events and deterministic job state](diagrams/sequence-record.png)

### Apply a late event to a terminal job

A requeue that sorts after the completion is stored for audit but leaves the job terminal (L2-016 AC2).

![Apply a late event to a terminal job — Ledger events and deterministic job state](diagrams/sequence-late-event.png)

## Retry claims (405)

New claims carry the last effective requeue’s logical timestamp, or zero for a first attempt. Keep it apart from UpdatedTimestamp because a repeated key or hold can also change that field. During replay compare the claim with the current retry and enforce hold and NotBefore using ledger time at millisecond precision. A legacy claim lacks the stamp and still obeys the deadline. Ignore obsolete claims without changing attempt counts. Recheck the intent after the claim window. When replay revokes local ownership the existing worker supersession path stops the run before that worker can take another attempt.

# Leave a factory

## Overview

A computer leaves its factory when its owner confirms in the settings drawer. Its running jobs are either handed back to the queue for another member, without using up an attempt, or cancelled. The other members are told, the node announces that it is leaving, and it forgets the factory: the secrets go from the credential store, and the ledger is cleared. The order matters. Jobs are stopped and their final events are sent before the node loses the key it would need to send them.

- **requeue**: the run stops and `JobRequeued { consumesAttempt: false }` puts the job back to `Queued` with its attempt count unchanged (L2-006 AC2). This is the default.
- **cancel**: the run stops and `JobCancelled` ends the job.
- **sequence floor**: the highest ledger sequence this node used. Clearing keeps it, so after joining again the node's new events never reuse a sequence that peers already hold.

## Description

- **`LeaveService.LeaveAsync(mode)`** (`backend/src/Tutti.Node/Factory/LeaveService.cs`), in order:
  1. If the node is in no factory, it answers `404`.
  2. `JobWorker.Hold()`: the worker claims nothing new until leaving ends.
  3. `JobWorker.StopAllAsync(onStop, 5 s)`: cancels each run's own token, which stops the agent process. When a run ends because of this, the worker records the event `onStop` returns (`JobRequeued` or `JobCancelled`) instead of a completion. It waits up to 5 s for the runs to end (AC2).
  4. `LedgerReplicator.FlushAsync(2 s)`: waits until the outbox has published those events to the peers (044).
  5. `FactoryService.LeaveAsync()`: deletes the current and previous secret entries and the `factory_membership` row, and clears `CurrentFactory`. Presence ends its session and sends `Leave`, so peers mark the node offline at once (AC1).
  6. `LedgerStore.ClearAll()`: in one transaction, it records each origin's highest sequence in `ledger_origin_floor`, then deletes `ledger_events` and `jobs`. `AppendNext` starts from the larger of the floor and the stored maximum.
  7. Releases the hold and answers `200 { requeued, cancelled }`.
- **`POST /api/factory/leave`** (`Api/FactoryEndpoints.cs`): the body is optional. `runningJobs` is `requeue` (the default) or `cancel`. Anything else is `400` naming `runningJobs`.
- **After leaving** (AC3): the node is in no factory, so presence runs no inbox and no key is held. Datagrams under the old key are never opened; they go unread. Members still on the old key see the node as offline.
- **Worker changes** (`Worker/JobWorker.cs`): each run gets a cancellation source linked to the host's. `_stops` maps a job to the event to record when it is stopped on purpose. A run cancelled that way records the event and does not complete. A host shutdown still leaves the job `Running` for start-up recovery, as before.
- **UI**: the leave dialog in the settings drawer (`frontend/projects/tutti/src/app/settings/leave-factory-dialog`, mocks `docs/mocks/dialogs/leave-factory`) already shows the running-job count and the default, busy and failed states. It sends `{ runningJobs: "requeue" }`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-006`](../../../specs/L2.md#l2-006-leave-a-factory) | [`L1-002`](../../../specs/L1.md#l1-002-factory-creation-and-membership) | A node leaves its factory: it requeues or cancels its running jobs, broadcasts `Leave`, deletes the secret and clears the local ledger. |

## Diagrams

### System context

Peers learn about the jobs before they learn that the node is gone.

![System context — Leave a factory](diagrams/c4-context.png)

### Components

`LeaveService` only orders the steps. Each step belongs to the component that already owns that state.

![Components — Leave a factory](diagrams/c4-component.png)

### Class structure

Two new worker operations, a flush and a clear make leaving possible.

![Class structure — Leave a factory](diagrams/class.png)

### Leaving with a running job

The requeue event goes out while the node can still seal it, and `Leave` follows.

![Leaving with a running job — Leave a factory](diagrams/sequence-leave.png)

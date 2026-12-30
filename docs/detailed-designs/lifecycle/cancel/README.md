# Cancel jobs across the factory

## Overview

A member can cancel any job that has not finished, from any computer. A waiting job leaves the queue at once. A running job is stopped by the computer running it within 7 s, and no agent process from it is left behind. The cancel is a ledger event, so it reaches the running computer the same way every other change does.

- **cancel request** — a `JobCancelRequested` ledger event, written by the node the user asked
- **stop** — the running node cancels the run: the agent gets a graceful signal, and its whole process tree is killed 5 s later if it has not exited
- **Cancelling…** — a `Running` job with `cancelRequested`, shown while its node is stopping it

## Description

- **`POST /api/jobs/{id}/cancel`** (`JobEndpoints`) — `404` for an unknown job (L2-027 AC4); `409` "The job has already finished" for `Succeeded`, `Failed` or `Cancelled` (AC2). Otherwise it records `JobCancelRequested` (once; a second request records nothing) and answers `202` with `{ jobId, status, cancelRequested }`. The reducer turns a `Blocked` or `Queued` job `Cancelled` at once; a `Running` job keeps running with `cancelRequested: true`.
- **Clients (L2-067, issue 104)** — `POST /api/jobs/{id}/cancel` is on the client allowlist (`ClientRoutes`). With a token, the endpoint looks the job up through `JobEndpoints.Visible`, so a job the client did not send, or one queued in the app, is `404` and records nothing (AC2); its own finished job is `409` as above (AC3). The `JobCancelRequested` it records carries `client` (`JobClient`: id, name and kind, as the token is now); a cancel from the app carries none. The reducer keeps the first requester in `JobState.CancelledBy`, which `JobSummary` and `GET /api/jobs/{id}` return as `cancelledBy`. The Jobs row's note then reads "Cancelled by <client name>" (AC4); the job's page leads with "Cancelled by <client name> · Retry queues it again from attempt 1." and its History reads "Cancel requested by <client name>" and "Cancelled by <client name>". Retry stays an owner route (L2-062).
- **Reaching the running node** — `LedgerReplicator` multicasts the event at once ([Replicate ledger events](../../ledger/replication/README.md)); the issue's directed `CancelRequest` message is not needed. Anti-entropy ([045](../../../issues/045-anti-entropy.md)) repairs a lost datagram.
- **Stopping** — `JobWorker` listens to `LedgerStore.JobChanged`. When a job it runs is `Running` with `cancelRequested`, `StopForCancel` marks the run as stopping with a `JobCancelled { reason: "cancelled" }` builder and cancels the run's token, the mechanism [leave a factory](../../factory/leave-factory/README.md) uses. `ProcessRunner` sends SIGTERM, waits `StopGrace` (5 s) and then kills the entire process tree (L2-027 AC1). The run records `JobCancelled` instead of `JobCompleted`, and frees its slot. A cancel that lands while the claim is being written is checked again right after the run starts.
- **A run that finishes first** — if the agent completes before the cancel arrives, `JobCompleted` wins; the job is terminal and a later cancel is `409`.
- **Claim window** — a job cancelled while nodes hold intents for it is `Cancelled`, so no node claims it ([Claim protocol](../../scheduling/claim-protocol/README.md)).
- **Drawer** (`JobDetail`, MP JobDetailDrawer) — the footer shows **Cancel job** (danger, square icon) while the job is `Blocked`, `Queued` or `Running` and no cancel is pending, and a busy **Cancelling…** button while a running job is stopping; the eyebrow's status label reads "Cancelling…". `Succeeded`, `Failed` and `Cancelled` jobs show neither (L2-038 AC3).
- **`CancelJobDialog`** (`src/app/jobs/cancel-job-dialog/`, MP CancelJobDialog, mocks `dialogs/cancel-job` default, busy, failed) — `tutti-dialog` "Cancel “<title>”?". For a running job: "The agent on <computer> stops within a few seconds and its unpushed work is discarded."; for a waiting job: "The job leaves the queue and no computer will run it." **Keep running** has focus. **Cancel job** posts; while busy it reads "Cancelling…" and both buttons are disabled. On `202`, or `409` when the job finished first, the dialog closes and the drawer reloads the job, so the status changes without a page reload (L2-038 AC5); the `job:<id>` scope then brings `Cancelled`. Any other failure keeps it open with "The job wasn't cancelled. Tutti on this computer didn't answer. Try again."
- **Jobs that wait on it** — the dialog names the `Blocked` jobs that wait on this one: "1 job waits on this one and will be cancelled too: <title>." They are cancelled with it by [job dependencies](../../pipelines/dependencies/README.md) (L2-032, slice 059).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-027`](../../../specs/L2.md#l2-027-cancel-and-retry) | [`L1-009`](../../../specs/L1.md#l1-009-job-lifecycle-control-and-recovery) | AC1: a peer's running job cancelled from another node is `Cancelled` everywhere within 7 s, with no agent process left. AC2: `409` for a `Succeeded` job. AC4: `404` for an unknown job. |
| [`L2-067`](../../../specs/L2.md#l2-067-clients-cancel-their-own-jobs) | [`L1-021`](../../../specs/L1.md) | A client cancels the jobs it sent, with the results above; any other job is `404` to it. The job records the client, and the Jobs page and the job's page read "Cancelled by <client name>". |
| [`L2-038`](../../../specs/L2.md#l2-038-job-detail-drawer) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | AC5: **Cancel job**, confirmed in the dialog, sends the cancel and the status changes to `Cancelled` without a reload. |

## Diagrams

### System context

Any computer asks; the computer running the job stops it.

![System context — Cancel jobs across the factory](diagrams/c4-context.png)

### Class structure

The endpoint writes the request; the worker that owns the run acts on it.

![Class structure — Cancel jobs across the factory](diagrams/class.png)

### Cancel a peer's running job

The request and the result both travel as ledger events.

![Cancel a peer's running job — Cancel jobs across the factory](diagrams/sequence-cancel.png)

## Reconnecting runner (408, L2-027 AC5)

Project the earliest request timestamp. Keep the ledger Running until a stop or valid result wins. WorkflowFacts counts running jobs with cancellation requested separately across the run tree. In the drawer, combine peer status with the first request time and latest runner signal (claim, start or heartbeat). Never infer a stop from elapsed time.

The current owner cancels a live token as usual. On startup or a replicated request, queue any stranded local claim for review by the single worker loop. Skip active and pending claims. A never-started claim needs no process cleanup. For a started job verify its saved process identity and stop the tree. If evidence is missing or cleanup fails, leave it pending and retry. Re-read ownership and status before recording JobCancelled. Duplicate requests coalesce. No remote takeover or lease expiry is required.

# Retry failed and cancelled jobs

## Overview

A job that failed, or that someone cancelled, can be run again from its drawer. The retry is a new job with the same draft and a `retryOf` link to the original, so the original keeps its history and result, and the new job starts from attempt 1.

- **retry** — a new `JobCreated` with the original's draft and `retryOf` set to the original job ID
- **retryable** — a job whose status is `Failed` or `Cancelled`

## Description

- **`POST /api/jobs/{id}/retry`** (`JobEndpoints`) — `404` for an unknown job; `409` "Only a failed or cancelled job can be retried" for any other status; `503` while storage is unhealthy. Otherwise `JobSubmission.Submit(original.Draft, retryOf: id)` records `JobCreated { retryOf }` and the endpoint answers `202` with `Location: /api/jobs/{newId}` and `{ jobId, status, deduplicated, retryOf }` (L2-027 AC3).
- **Same draft** — kind, title, prompt, repository, capabilities, priority, dependencies, deduplication key and attempt limit are copied unchanged. A job with dependencies starts `Blocked`, otherwise `Queued`.
- **Deduplication** — the retry passes the same L2-021 check as any submission. If an active retry of the same draft already exists, its ID is returned with `deduplicated: true`, so pressing Retry twice runs the job once.
- **Running it** — the new job replicates like any other ([Replicate ledger events](../../ledger/replication/README.md)) and is claimed through the [claim protocol](../../scheduling/claim-protocol/README.md), with `attemptCount` 0.
- **Drawer** (`JobDetail`, MP JobDetailDrawer) — **Retry** (secondary, `rotate-ccw` icon) shows in the footer only for `Failed` and `Cancelled` jobs, so never beside **Cancel job** and never for `Succeeded` (L2-038 AC3). While the request is open it is busy and reads "Retrying…". A failed job's message ends "Retry queues it again from attempt 1." (MP copy).
- **Toast** — on `202` a success toast "Retry queued" with the job's title in quotes and **View job**, which opens the new job's drawer (MP toast `retried`, mock `notifications/job-toast/retried`). Any failure shows a danger toast "The job wasn't retried" — "Tutti on this computer didn't answer. Try again."

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-027`](../../../specs/L2.md#l2-027-cancel-and-retry) | [`L1-009`](../../../specs/L1.md#l1-009-job-lifecycle-control-and-recovery) | AC3: retrying a `Failed` job answers `202` with a new `jobId`, and the new job's `retryOf` is the original ID. |
| [`L2-038`](../../../specs/L2.md#l2-038-job-detail-drawer) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | AC3: a `Succeeded` job shows neither **Cancel job** nor **Retry**. |

## Diagrams

### Class structure

Retry reuses submission; only the link is new.

![Class structure — Retry failed and cancelled jobs](diagrams/class.png)

### Retry a failed job

The drawer posts, the node records a linked job, and a toast opens it.

![Retry a failed job — Retry failed and cancelled jobs](diagrams/sequence-retry.png)

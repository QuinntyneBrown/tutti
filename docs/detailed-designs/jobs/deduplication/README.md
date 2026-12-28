# Deduplicate active jobs

## Overview

Users and scripts often submit the same work twice: a double click, a retried request, a nightly trigger that fires while yesterday's run is still going. Each duplicate would start a second agent run with the same prompt. Before creating a job, the node looks for an active job with the same deduplication identity and returns it instead, so the caller gets an answer that points at the work already in progress.

- **deduplication identity** — (dedupKey) when `dedupKey` is set; otherwise (repository URL, repository ref, SHA-256 of the prompt). Stored as a SHA-256 hex digest of the length-prefixed parts
- **active job** — a job whose status is `Blocked`, `Queued` or `Running`

## Description

- **`DedupIdentity.Of(draft)`** (`backend/src/Tutti.Node/Jobs/DedupIdentity.cs`) — builds the identity. Each part is length-prefixed before hashing, so different tuples never collide by concatenation. When `ModelTier` is set (and no explicit `DedupKey` is given), `("tier", draft.ModelTier)` is appended so submissions at different tiers do not deduplicate into one job (L2-312 AC1); when `ModelTier` is null, the hash is unchanged. Two drafts that differ only in title, priority or capabilities have the same identity.
- **Read model** — migration 3 adds `jobs.dedup_identity` and the index `ix_jobs_dedup (dedup_identity, status)`; `LedgerStore` writes it on every projection.
- **`LedgerStore.FindActiveDuplicate(identity)`** — returns the oldest active job with that identity, if any.
- **`JobSubmission.Submit`** — under its lock, looks up a duplicate first and returns `{ jobId: existing, status, deduplicated: true }` without writing an event; otherwise records `JobCreated`. The lock makes the check and the write atomic for this node; two nodes accepting the same draft at once are handled by superseding (slice 046).
- A finished job (Succeeded, Failed or Cancelled) never blocks a new submission, so re-running work is always possible.
- **Superseding concurrent duplicates** (L2-021 AC3, slice 046): two nodes can each create a job before either has heard of the other's. Nothing is recorded for it. `LedgerStore.Project` derives the same result on every node from the jobs it holds.
  - After reducing a job's events, if the job is `Blocked` or `Queued`, it looks among the jobs with the same `dedup_identity` for earlier ones. Earlier means a smaller (created HLC, job ID).
  - An earlier job counts if this job was created at most 2 s after it, in HLC milliseconds, and it had not finished before this job was created (a terminal state with `updated_hlc` at or before this job's creation).
  - Jobs that are themselves superseded do not count. The earliest one that counts becomes `supersededBy`, and the job becomes `Cancelled` with reason `superseded: <jobId>`.
  - Each batch of new events is projected oldest job first. When a job is new, or its status or `supersededBy` changes, its identity is marked. Each marked identity then gets one pass over its `Blocked`, `Queued` and `Cancelled` jobs from that job onwards, in creation order. Jobs created at the same HLC sort by ID, so the pass repeats until nothing changes, at most three times. The result therefore does not depend on which `JobCreated` arrived first, and a heartbeat costs no pass.
  - The earlier job is looked up only inside the 2 s window, through the index `ix_jobs_dedup_created (dedup_identity, created_hlc)`, oldest first. The lookup stops at the first job that counts.
  - A job already `Running` is left alone: this cannot be undone safely. With replication taking milliseconds and the claim window (050) longer than that, the later job is superseded before anyone claims it.
  - `FindActiveDuplicate` and the worker skip it, because it is `Cancelled`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-021`](../../../../docs/specs/L2.md#l2-021-deduplicate-active-jobs) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | Before a job is created, the node looks for a job in `Blocked`, `Queued` or `Running` status with the same deduplication identity. The identity is (`dedupKey`) when `dedupKey` is set, and otherwise (repository URL, repository ref, SHA-256 of `prompt`). If such a job exists, its ID is returned instead. |
| [`L2-312`](../../../../docs/specs/L2.md#l2-312-select-a-model-tier-on-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | When `modelTier` is set on a draft without a `dedupKey`, distinct tiers produce distinct deduplication identities. |

## Diagrams

### System context

A duplicate submission is answered by the node without creating work.

![System context — Deduplicate active jobs](diagrams/c4-context.png)

### Containers

The lookup uses an index on the jobs read model.

![Containers — Deduplicate active jobs](diagrams/c4-container.png)

### Components

`JobSubmission` checks for a duplicate before it records an event.

![Components — Deduplicate active jobs](diagrams/c4-component.png)

### Class structure

The identity is computed from the draft alone.

![Class structure — Deduplicate active jobs](diagrams/class.png)

### Submit a duplicate draft

No event is written; the caller gets the existing job (L2-021 AC1).

![Submit a duplicate draft — Deduplicate active jobs](diagrams/sequence-duplicate.png)

### Two nodes accept the same draft at once

Each node reaches the same answer from the same two jobs, whichever arrives first.

![Two nodes accept the same draft at once — Deduplicate active jobs](diagrams/sequence-supersede.png)

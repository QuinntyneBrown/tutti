# Deduplicate active jobs

## Overview

Users and scripts often submit the same work twice: a double click, a retried request, a nightly trigger that fires while yesterday's run is still going. Each duplicate would start a second agent run with the same prompt. Before creating a job, the node looks for an active job with the same deduplication identity and returns it instead, so the caller gets an answer that points at the work already in progress.

- **deduplication identity** — (kind, dedupKey) when `dedupKey` is set; otherwise (kind, repository URL, repository ref, SHA-256 of the prompt). Stored as a SHA-256 hex digest of the length-prefixed parts
- **active job** — a job whose status is `Blocked`, `Queued` or `Running`

## Description

- **`DedupIdentity.Of(draft)`** (`backend/src/Tutti.Node/Jobs/DedupIdentity.cs`) — builds the identity. Each part is length-prefixed before hashing, so different tuples never collide by concatenation. Two drafts that differ only in title, priority or capabilities have the same identity.
- **Read model** — migration 3 adds `jobs.dedup_identity` and the index `ix_jobs_dedup (dedup_identity, status)`; `LedgerStore` writes it on every projection.
- **`LedgerStore.FindActiveDuplicate(identity)`** — returns the oldest active job with that identity, if any.
- **`JobSubmission.Submit`** — under its lock, looks up a duplicate first and returns `{ jobId: existing, status, deduplicated: true }` without writing an event; otherwise records `JobCreated`. The lock makes the check and the write atomic for this node; two nodes accepting the same draft at once are handled by superseding (slice 046).
- A finished job (Succeeded, Failed or Cancelled) never blocks a new submission, so re-running work is always possible.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-021`](../../../../docs/specs/L2.md#l2-021-deduplicate-active-jobs) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | Before a job is created, the node looks for a job in `Blocked`, `Queued` or `Running` status with the same deduplication identity. The identity is (`kind`, `dedupKey`) when `dedupKey` is set, and otherwise (`kind`, repository URL, repository ref, SHA-256 of `prompt`). If such a job exists, its ID is returned instead. |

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

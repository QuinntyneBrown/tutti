# Job dependencies

## Overview

A pipeline is a chain of jobs: spec, design, implement, test, review. Each one may run only after the ones it depends on have succeeded, and it should not run at all when one of them fails. Every node must agree on this without extra messages. So a job's `Blocked`, `Queued` or `Cancelled` state is computed from its own events and the states of its dependencies, in the same way on every node.

- **dependency** — a job ID in the draft's `dependsOn`; it must already exist
- **waiting job** — a job with `dependsOn`; it starts `Blocked`
- **outcome** — what the dependencies decided: all `Succeeded` (the job is queued) or one `Failed` or `Cancelled` (the job is cancelled)
- **cycle** — a job that would wait on itself, directly or through other jobs

## Description

- **Refusing a draft** (`JobSubmission.Submit`) — inside the submission lock, each `dependsOn` ID must be a job this node knows; otherwise `400` with `code: "unknown-dependency"` and `errors.dependsOn: ["There is no job <id>."]` (L2-032 AC3). IDs are made by the node, so a new job can never be named by an earlier one. A cycle can only appear through deduplication (L2-021): a draft that matches an active job *is* that job, so if that job is among the draft's dependencies, or what they wait on, the answer is `400` with `code: "dependency-cycle"` and "Job <id> would wait on itself." (AC4). The same checks run for a retry.
- **Outcome** (`DependencyOutcome.Of`) — a dependency that is `Failed` or `Cancelled` decides `Cancelled` with reason `dependency-failed: <id>` (the earliest such change in HLC order, then the lowest ID); when every dependency is `Succeeded` it decides `Queued`, at the latest success; otherwise nothing is decided and the job stays `Blocked`, including while a dependency has not reached this node yet.
- **Reducer** (`JobReducer.Reduce(events, dependencies)`) — while folding the job's events in HLC order, a `Blocked` job takes the outcome at the point where it happened, before any later event of its own. So `JobClaimed` after the unblocking applies, and a `JobCancelRequested` before it wins. `UpdatedTimestamp` becomes the deciding change's timestamp, which starts a fresh round for the [claim protocol](../../scheduling/claim-protocol/README.md); a cancelled job gets `completedAt` from it.
- **Re-projection** (`LedgerStore.ProjectAll`) — the `job_dependencies` table (migration 11, backfilled from existing jobs) records who waits on whom. When a job's state changes, the store re-projects every job that waits on it, in the same transaction, and so on down the chain. `JobChanged` fires for each, so the worker claims a newly queued job and the UI hears `jobs` and `job:<id>`. Because every node holds the same events, every node computes the same states (AC1: queued on every node within 1 s of the success replicating); a cancel cascades the same way (AC2).
- **Cancel dialog** — `CancelJobDialog` now names the `Blocked` jobs that wait on the job, which are cancelled with it: "1 job waits on this one and will be cancelled too: Review CSV export." (MP CancelJobDialog, mock `dialogs/cancel-job`).
- **Not here** — passing dependency results into the downstream preamble (AC5) and the dependency picker in the New job dialog are in [Dependency context](../dependency-context/README.md) (slice [060](../../../issues/060-pipeline-context-and-picker.md)).

### Steps of a workflow

A job that depends on a failed job is always cancelled. A workflow step that may be skipped or repaired avoids this: the jobs after it don't exist until it is done ([When a step fails](../../workflows/run-workflow/README.md#when-a-step-fails)).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-032`](../../../specs/L2.md#l2-032-job-dependencies) | [`L1-010`](../../../specs/L1.md#l1-010-job-pipelines) | AC1: B is `Queued` within 1 s on every node when A succeeds. AC2: B is `Cancelled` with `dependency-failed: <A id>` when A fails. AC3: `400 unknown-dependency`. AC4: `400 dependency-cycle`. |

## Diagrams

### Class structure

Submission refuses bad drafts; the store and reducer derive the states.

![Class structure — Job dependencies](diagrams/class.png)

### A dependency finishes

The store re-projects the jobs that wait on a job whenever it changes.

![A dependency finishes — Job dependencies](diagrams/sequence-unblock.png)

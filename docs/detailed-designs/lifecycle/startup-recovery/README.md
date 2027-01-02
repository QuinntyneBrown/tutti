# Recover interrupted jobs at start-up

## Overview

When a node is killed, loses power or crashes, its ledger still shows its jobs `Running` on it. Nobody else may notice for 20 s, and in isolated mode nobody else exists. So the node cleans up its own runs as soon as it starts, before it claims anything new.

- **interrupted run** — a job the ledger shows `Running` on this node when the node starts; this process has run nothing yet, so the run belonged to an earlier one

## Description

- **Where** — `JobWorker.ExecuteAsync` calls `RecoverInterrupted` first, before it subscribes to ledger changes and before the first `FillSlots`, so recovery always comes before a claim (L2-026 AC1). `StorageStartup`, an earlier hosted service, has already opened the database and loaded the node identity; with storage unavailable there is nothing to recover.
- **What** — every `Running` job whose `node` is this node:
  - attempts remain (`attemptCount + 1 < maxAttempts`) — `JobRequeued { node: self, reason: "interrupted", consumesAttempt: true }`: the job is `Queued` with `attemptCount` incremented (AC1), and the normal claim path picks it up, here or on a peer;
  - last attempt — `JobCompleted { node: self, outcome: Failed, summary: "Interrupted by node restart" }` (AC2).
- **With peers** — both events replicate. If the [lease monitor](../lease/README.md) on a peer already expired the lease while the node was down, the job is no longer `Running` here and recovery skips it; if both happen at once, the reducer applies the first event only.
- **A clean stop** — a node that shuts down leaves its runs `Running` (the agents are stopped with the process), so they are recovered the same way on the next start.

### After the requeue

The next attempt goes on in the interrupted one's checkout and session. See [Go on from the last attempt](../../agents/job-workspace/README.md#go-on-from-the-last-attempt).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-026`](../../../specs/L2.md#l2-026-recover-interrupted-jobs-at-start-up) | [`L1-009`](../../../specs/L1.md#l1-009-job-lifecycle-control-and-recovery) | AC1: a node killed on attempt 1 of 3 writes `JobRequeued` before it claims anything, and `attemptCount` is 1. AC2: on attempt 3 of 3 the job becomes `Failed` with "Interrupted by node restart". |

## Diagrams

### Restart after a crash

Recovery runs once, before the worker claims.

![Restart after a crash — Recover interrupted jobs at start-up](diagrams/sequence-recovery.png)

## Interrupted again and again (554, L2-361)

A job that crashes the node would run again right after each restart and interrupt the other running jobs with it. `AttemptPolicy.AfterInterruption` counts how many attempts in a row ended with the cause `interrupted`, from the job's events. The first one sets no wait. Later ones set `notBefore` to the waits of [L2-270](../../../specs/L2.md#l2-270-automatic-retries), which every version of the ledger already knows.

- Start-up recovery and the lease monitor both use it, so the job is held back on the next computer as well.
- The node can't tell which of several running jobs caused a crash. All that were interrupted twice in a row wait, each for a slightly different time.
- `Evaluation.Spent` ignores the first interruption in a row. A later one counts, so that a step that may be missing and always crashes the node doesn't hold up its workflow.

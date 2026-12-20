# Capability matching and eligibility

## Overview

A job can say what it needs: an operating system, an agent, a tool, or a label the owner gave a computer. Only a computer with all of it may run the job, and when no online computer has it the job waits rather than fails. The user has to see that, both when they write the job and while it waits, or a queued job looks stuck for no reason. One rule decides this for the worker and for the warnings.

- **required capabilities** — the job's `requiredCapabilities`, plus `tool:git` when it names a repository
- **eligible** — accepting, a free slot, and every required capability (a usable agent is `agent:<profile>`, advertised only for installed agents)
- **unrunnable** — a queued job that no online computer (this one or an online peer) could run

## Description

- **`Eligibility`** (`backend/src/Tutti.Node/Scheduling/Eligibility.cs`) — `Required(draft)`, `Missing(draft, capabilities)`, `CanTake(draft, accepting, freeSlots, capabilities)` and `MissingOnline(draft, onlineNodes)`, which returns null when some online node has everything, and otherwise what the closest node (fewest missing) lacks.
- **`JobWorker`** — picks only queued jobs with nothing `Missing` against `NodeCapabilities.All` (on top of accepting, slots and kinds from [Node settings API and capabilities](../node-settings/README.md)). Across the mesh, only eligible nodes send claim intents (slice 050).
- **`UnrunnableJobs`** — `GET /api/jobs` annotates each queued summary with `missingCapabilities` from `MissingOnline` over this node and the online peers in `PeerTable`. The list carries no time rule; the UI waits 10 s.
- **`GET /api/node`** — now also lists this computer's `capabilities`, for the New job dialog.
- **Board row** (`job-view.ts`, MP job row) — a queued job that has waited 10 s or more and has `missingCapabilities` reads "Needs os:macos · queued 2 min". `JobsStore` reloads on the `peers` scope as well as `jobs`, so a computer coming online clears it.
- **Job detail drawer** — the same job shows a warning `InlineMessage`: "No online computer can run this job. It needs os:macos, and stays queued until a computer that has it is online." (Magic Patterns JobDetailDrawer, mock `dialogs/job-detail/unrunnable`).
- **New job dialog** (L2-037 AC4) — `unavailableCapabilities(picked, this computer, peers)` lists picked capabilities that neither this computer nor any online peer has; the Required capabilities field shows the form-field warning "No online computer has gpu. The job will wait until one joins." (Magic Patterns NewJobDialog, mock `dialogs/new-job/invalid`).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-022`](../../../../docs/specs/L2.md#l2-022-capability-matching) | [`L1-007`](../../../../docs/specs/L1.md#l1-007-distributed-scheduling-and-claiming) | A node is eligible only when it accepts work, has a free slot, has every required capability and a usable agent, and git for a repository. AC1: only the matching node claims. AC2: after 10 s a job nobody online can run warns "No online computer can run this job" with the missing capabilities, and stays `Queued`. |
| [`L2-037`](../../../../docs/specs/L2.md#l2-037-new-job-dialog) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | AC4: a picked capability no online computer has shows "No online computer has <capability>". |

## Diagrams

### Class structure

One static rule, used by the worker and by the job list.

![Class structure — Capability matching and eligibility](diagrams/class.png)

### Warn about a job nobody can run

The node works out what is missing; the UI decides when to show it.

![Warn about a job nobody can run — Capability matching and eligibility](diagrams/sequence-warning.png)

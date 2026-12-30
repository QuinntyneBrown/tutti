# Capability matching and eligibility

## Overview

A job can say what it needs: an operating system, an agent, a tool, or a label the owner gave a computer. Only a computer with all of it may run the job, and when no online computer has it the job waits rather than fails. The user has to see that, both when they write the job and while it waits, or a queued job looks stuck for no reason. One rule decides this for the worker and for the warnings. A program that sends jobs gets the same answer: when no computer can take a job, the submit answer and the job say why in plain words (L2-069), so the program can tell its user instead of waiting blind.

- **required capabilities** — the job's `requiredCapabilities`, plus `tool:git` when it names a repository, plus `tier:<slug>` (or `agent:<name>:tier:<slug>` when an explicit agent is also required) when `modelTier` is set (L2-312 AC2)
- **eligible** — accepting, a free slot, and every required capability (a usable agent is `agent:<profile>`, advertised only for installed agents)
- **unrunnable** — a queued job that no online computer (this one or an online peer) could run
- **waiting** — `{ reason, message, capabilities? }` on a queued job no computer can take now: the first of `no-computer-accepting`, `missing-capabilities`, `no-agent` and `all-busy` that applies

## Description

- **`Eligibility`** (`backend/src/Tutti.Node/Scheduling/Eligibility.cs`) — `Required(draft)`, `Missing(draft, capabilities)`, `CanTake(draft, accepting, freeSlots, capabilities)` and `MissingOnline(draft, onlineNodes)`, which returns null when some online node has everything, and otherwise what the closest node (fewest missing) lacks.
- **`JobWorker`** — picks only queued jobs with nothing `Missing` against `NodeCapabilities.All` (on top of accepting, slots from [Node settings API and capabilities](../node-settings/README.md)). Across the mesh, only eligible nodes send claim intents (slice 050).
- **`UnrunnableJobs`** — `GET /api/jobs` annotates each queued summary with `missingCapabilities` from `MissingOnline` over this node and the online peers in `PeerTable`. The list carries no time rule; the UI waits 10 s.
- **`Waiting.For(draft, computers, factory)`** (same file, slice 106) — L2-069's check over `Candidate(accepting, freeSlots, capabilities)` for this computer and each online peer. Each step keeps only the computers that passed the steps before it: accepting, then `MissingOnline` over those (null means one has everything), then any `agent:*` capability among those with everything, then a free slot. The first step that leaves none gives the reason; L2-069's sentence is built from the missing capabilities ("a, b and c") and the factory's name. A computer on its own has no factory, so its sentence ends "until a computer with <capabilities> is online".
- **Where `waiting` appears** — `UnrunnableJobs.WaitingFor(job)` works it out as it is read, never in the reducer, so it is neither stored nor replicated: on the `202` of `POST /api/jobs`, on `GET /api/jobs/{id}` (as `JobState.Waiting`, set only on that answer) and on each queued row of `GET /api/jobs` (`JobSummary.Waiting`). It is null for any job that is not `Queued`, so it is gone once the job is claimed (AC4); a `Blocked` job waits on its dependencies instead.
- **`GET /api/node`** — now also lists this computer's `capabilities`, for the New job dialog.
- **Board row** (`job-view.ts`, MP `JobRow` `stuck`) — a queued row whose `waiting` has any reason but `all-busy` reads "No computer can take this job" in the warning colour and the sans face (`JobRow.noteTone: 'warning'`, `.job-list__note--warning`). Otherwise a queued job that has waited 10 s or more and has `missingCapabilities` still reads "Needs os:macos · queued 2 min". `JobsStore` reloads on the `peers` and `node` scopes as well as `jobs`, so a computer coming online, or this computer's owner turning Accept jobs on, changes it.
- **Job page** (MP Job Detail, job `no-computer`; mocks `job/no-computer` and `job/unrunnable`) — for the same reasons the page leads with a warning `InlineMessage`: the message's first sentence, "No computer can take this job.", in bold, then the rest, with each missing capability in mono. Its **Computer** fact reads "None can take it" in the warning colour. `all-busy` shows no warning: the job starts when a slot frees. This replaces L2-022's earlier "No online computer can run this job" warning, and shows at once rather than after 10 s, since the node has decided. `JobDetailStore` reloads a queued job on the `peers` and `node` scopes too.
- **New job dialog** (L2-037 AC4) — `unavailableCapabilities(picked, this computer, peers)` lists picked capabilities that neither this computer nor any online peer has; the Required capabilities field shows the form-field warning "No online computer has gpu. The job will wait until one joins." (Magic Patterns NewJobDialog, mock `dialogs/new-job/invalid`).

### Waiting for a suspended agent

`Waiting.For` returns `agent-limit` or `agent-signed-out` when an accepting computer lacks nothing but a suspended agent, and no other computer can take the job. With several, it names the one that is back first. See [Usage limits and sign-in](../../agents/agent-profiles/README.md#usage-limits-and-sign-in).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-022`](../../../../docs/specs/L2.md#l2-022-capability-matching) | [`L1-007`](../../../../docs/specs/L1.md#l1-007-distributed-scheduling-and-claiming) | A node is eligible only when it accepts work, has a free slot, has every required capability and a usable agent, and git for a repository. AC1: only the matching node claims. AC2: after 10 s a job nobody online can run warns "No online computer can run this job" with the missing capabilities, and stays `Queued`. |
| [`L2-069`](../../../../docs/specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) | [`L1-021`](../../../../docs/specs/L1.md#l1-021-client-job-api) | When no computer can take a job, the submit answer and `GET /api/jobs/{id}` carry `waiting: { reason, message }`, checked in order (accepting, capabilities, agent, slots); the job page warns and its **Computer** fact reads "None can take it"; the row shows the reason in the warning colour. |
| [`L2-037`](../../../../docs/specs/L2.md#l2-037-new-job-dialog) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | AC4: a picked capability no online computer has shows "No online computer has <capability>". |
| [`L2-312`](../../../../docs/specs/L2.md#l2-312-select-a-model-tier-on-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | Nodes advertise `tier:<slug>` and `agent:<name>:tier:<slug>` for each installed non-suspended agent's configured tiers; `Eligibility.Required` and `Waiting.For` match tiers and describe missing tiers plainly. |

## Diagrams

### Class structure

One static rule, used by the worker and by the job list.

![Class structure — Capability matching and eligibility](diagrams/class.png)

### Warn about a job nobody can run

The node works out what is missing; the UI decides when to show it.

![Warn about a job nobody can run — Capability matching and eligibility](diagrams/sequence-warning.png)

### Say why no computer takes a job

A client sends a job no computer can take; the answer, the job and its page say why, and the reason changes as computers do (L2-069).

![Say why no computer takes a job — Capability matching and eligibility](diagrams/sequence-waiting.png)

## Update drains (407, L2-069 AC8)

JobWorker reports zero free slots while held and counts each pending or running reservation once under its lock. Presence, diagnostics and Waiting share that count. Only a current update drain explains an update wait. Filter by locality, acceptance and capabilities first. An available peer suppresses the warning. The owner drawer resolves the running title from node state so it stays out of replicated data. Refresh queue and drawer on node changes, including deferral.

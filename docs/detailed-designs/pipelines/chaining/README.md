# Chain jobs and workflows

## Overview

A pipeline in Tutti links independent units of work so each stage starts only after its prerequisites succeed. Existing job dependencies ([Job dependencies](../dependencies/README.md)) cover jobs waiting on other jobs. Chaining extends the same model across all four combinations: a job waiting on a job, a job waiting on a whole workflow, a workflow waiting on a job, and a workflow waiting on a whole workflow, as well as mixed prerequisite lists containing both jobs and workflows.

Chaining sits in the pipelines subsystem and coordinates the replicated job ledger with the local workflow engine on the originating computer. Unchained jobs, unchained workflows, and existing job-to-job dependencies retain their existing behaviour.

- **prerequisite** — active job or top-level workflow run named in `Runs after` (`dependsOn` or `dependsOnWorkflows`)
- **whole workflow** — top-level workflow run whose completion requires every branch, pause, review, generated task batch, repair attempt, and nested workflow in its tree to reach a terminal state
- **chained waiter** — job or workflow run created with one or more prerequisites that remains `Blocked` until every prerequisite succeeds
- **wait release** — single atomic transition moving a chained waiter out of `Blocked` when every prerequisite succeeds, or cancelling it when any prerequisite fails or is cancelled
- **transitive chain** — directed acyclic sequence of chained waiters spanning two or more hops across any mix of jobs and workflows

## Description

### Data model and wire contract

- **`JobDraft` (`backend/src/Tutti.Node/Jobs/JobDraft.cs`)** — gains an optional `IReadOnlyList<Guid>? DependsOnWorkflows` property serialized with `JsonIgnoreCondition.WhenWritingNull`, keeping unchained drafts byte-compatible with existing peers. `JobDraftParser` adds `"dependsOnWorkflows"` to `Known`, parses GUID items, deduplicates IDs, enforces a combined maximum of `32` items across `dependsOn` and `dependsOnWorkflows`, and rejects combining `dependsOnWorkflows` with `dependencyTrigger`.
- **`JobWorkflowDependenciesMet` (`backend/src/Tutti.Node/Ledger/LedgerEvents.cs`)** — new replicated `LedgerEvent` written once by the originating node when every workflow run in a job's `DependsOnWorkflows` reaches a successful terminal state. The event carries `IReadOnlyList<WorkflowDependencyResult> Workflows` (`RunId`, `Title`, `Status`, `TerminalJobIds`), allowing any peer that later claims the job to include prerequisite workflow context in its worker preamble without accessing the originating node's local workflow tables.
- **`JobState` and `JobReducer` (`backend/src/Tutti.Node/Ledger/JobState.cs`)** — `JobState` gains `WorkflowDependenciesMet` (`bool`, ignored when default) and `WorkflowResults` (`IReadOnlyList<WorkflowDependencyResult>?`, ignored when null). `JobReducer.Apply(JobCreated)` sets initial `Status` to `JobStatus.Blocked` whenever `DependsOn.Count > 0 || DependsOnWorkflows is { Count: > 0 }`. `DependencyOutcome.Of` returns `null` (staying `Blocked`) while `DependsOnWorkflows` is non-empty and `WorkflowDependenciesMet` is `false`, unless a job in `DependsOn` already ended `Failed` or `Cancelled`. `JobReducer.Apply(JobWorkflowDependenciesMet)` is idempotent: it records `WorkflowDependenciesMet = true` and `WorkflowResults` only while the job is `Blocked` and `WorkflowDependenciesMet` is `false`; if `DependsOn` is empty or already satisfied, the job transitions to `JobStatus.Queued` with `UpdatedTimestamp = e.Timestamp`. Because peers see `Status == Blocked` until `JobWorkflowDependenciesMet` replicates, no worker on any computer claims the job prematurely.
- **`RemoteEventGate` (`backend/src/Tutti.Node/Ledger/RemoteEventGate.cs`)** — admits `JobWorkflowDependenciesMet` when `Workflows` is non-empty, bounded to `32` entries, and carries valid non-empty IDs and titles up to `200` characters.
- **`WorkflowRequest` and `WorkflowRun` (`backend/src/Tutti.Node/Workflows/WorkflowDefinition.cs`, `WorkflowStore.cs`)** — `WorkflowRequest` gains optional `Guid[]? DependsOn` and `Guid[]? DependsOnWorkflows`. `WorkflowRun` gains optional `Guid[]? DependsOn`, `Guid[]? DependsOnWorkflows`, `string? WaitState` (`"Waiting"`, `"Released"`, or `"Cancelled"`), and `string? WaitReason` (`dependency-failed: <job-id>` or `dependency-failed: workflow:<run-id>`). Saved `WorkflowTemplate` definitions and exported workflow files exclude `DependsOn` and `DependsOnWorkflows`; **Use as draft** starts with empty `Runs after`.
- **SQLite schema (`backend/src/Tutti.Node/Storage/NodeDatabase.cs`)** — adds one migration creating two local tables and extending `workflow_runs`:
  - `workflow_runs`: nullable columns `wait_state TEXT`, `wait_reason TEXT`, `depends_on TEXT`, `depends_on_workflows TEXT`.
  - `workflow_job_waits (job_id TEXT NOT NULL, workflow_run_id TEXT NOT NULL, PRIMARY KEY (job_id, workflow_run_id))` with index on `workflow_run_id`: tracks jobs waiting on local workflow runs so `WorkflowService` locates affected jobs in constant time and `LedgerStore.ClearAll()` clears the table when leaving a factory.
  - `workflow_run_waits (run_id TEXT NOT NULL, target_kind TEXT NOT NULL, target_id TEXT NOT NULL, PRIMARY KEY (run_id, target_kind, target_id))` with index on `(target_kind, target_id)`: tracks workflow runs waiting on jobs (`target_kind = 'job'`) or top-level workflows (`target_kind = 'workflow'`).

### Validation and invalid choices

- **`JobSubmission.Submit` (`backend/src/Tutti.Node/Jobs/JobSubmission.cs`)** — validates `DependsOnWorkflows` inside `_gate` before creating any event:
  - Client tokens sending `DependsOnWorkflows` shall be refused in `JobEndpoints` with `400` (`"Only the owner can wait on a workflow."`).
  - Each workflow run ID shall exist in `WorkflowStore` (`400 unknown-dependency`), shall be a top-level run (`ParentRunId is null`; otherwise `400 invalid-dependency`), shall not be `Failed` or `Cancelled` (`400 invalid-dependency`), and shall respect `LocalOnly` (`target.Definition.LocalOnly && !draft.LocalOnly` → `400 unknown-dependency` / `local-dependency`).
  - Deduplication cycle checks (`Reaches`) traverse jobs (`DependsOn`), jobs' workflow waits (`DependsOnWorkflows`), workflow member jobs and nested sub-runs, and workflow upstream waits (`workflow_run_waits`), refusing any direct or transitive cycle with `400 dependency-cycle`.
  - When all `DependsOnWorkflows` already finished successfully at submission time, `JobSubmission` records `JobCreated` and `JobWorkflowDependenciesMet` atomically in one `RecordBatch` call; otherwise it persists `workflow_job_waits` in the same SQLite transaction as `JobCreated`.
- **`WorkflowService.Start` (`backend/src/Tutti.Node/Workflows/WorkflowService.cs`)** — validates `request.DependsOn` and `request.DependsOnWorkflows` inside `_gate` before writing any row:
  - Combined dependency count shall not exceed `32` (`400`).
  - Each job ID in `DependsOn` shall exist in `LedgerStore` (`400 unknown-dependency`), shall not be `Failed` or `Cancelled` (`400 invalid-dependency`), and shall not be `LocalOnly` when `Definition.LocalOnly` is `false` (`400 local-dependency`).
  - Each workflow run ID in `DependsOnWorkflows` shall exist in `WorkflowStore` (`400 unknown-dependency`), shall be a top-level run (`ParentRunId is null`, otherwise `400 invalid-dependency`), shall not equal `request.Id` (`400 dependency-cycle`), shall not be `Failed` or `Cancelled` (`400 invalid-dependency`), and shall respect `LocalOnly` (`400 local-dependency`).
  - Transitive reachability from all upstream targets back to `request.Id` shall be rejected with `400 dependency-cycle`.
  - Replaying `POST /api/workflows` with an existing `request.Id` compares `DependsOn` and `DependsOnWorkflows` alongside `Definition` and `Source`; mismatched prerequisites return `409 Conflict`, whereas identical replays return the existing run without creating duplicate work.
- **`WorkSchedules.Create` (`backend/src/Tutti.Node/Workflows/WorkSchedules.cs`)** — refuses requests that combine `Schedule for later` with `dependsOn` or `dependsOnWorkflows` (`400`).

### Whole-workflow completion, release once, and transitive evaluation

- **Whole-workflow terminal predicate (`WorkflowChaining.OutcomeOf`)** — evaluates a top-level workflow run `W` using `WorkflowStore.Get(W.Id)`:
  - While `W.HasPendingWork` is `true` — including `W.WaitState == "Waiting"`, any `Blocked`/`Queued`/`Running`/`Repairing` job, any `Blocked`/`Paused` pause, any `Waiting`/`Review`/`Auditing` task batch, or any `Deferred`/active nested `WorkflowSubRun` at any depth — the outcome is `Undecided`. Downstream waiters remain `Blocked`.
  - When `W.HasPendingWork` is `false` and `W.Status` is `"Succeeded"` or `"Completed with gaps"`, the outcome is `Succeeded` (matching `WorkflowProgress.Done`), carrying `store.TerminalJobs(W.Id)`.
  - When `W.HasPendingWork` is `false` and `W.Status` is `"Failed"` or `"Cancelled"`, the outcome is `Failed` with reason `dependency-failed: workflow:<W.Id>`.
- **Blocked workflow lifecycle** — when `WorkflowService.Start` creates a run `W2` with unresolved prerequisites, `WorkflowProgress.Initial` keeps every card, pause, and nested sub-run `Deferred: true` and `Status: "Blocked"`. `W2` is saved with `WaitState = "Waiting"` and `watched = 1`, emitting zero `JobCreated` events, zero pause emails, and zero nested sub-runs. `WorkflowRun.Status` returns `"Blocked"` while `WaitState == "Waiting"` (and `WorkflowRun.HasPendingWork` returns `true`), so downstream stages waiting transitively on `W2` stay `Blocked`.
- **Single-pass evaluation and immediate wakeup (`WorkflowChaining.Evaluate` in `WorkflowService.Tick`)** — `LedgerStore.JobChanged` signals `WorkflowScheduler` (via a `SemaphoreSlim` wakeup) so `WorkflowService.Tick()` runs promptly without waiting the full 2-second poll interval and without polling storms (L2-325 AC8). Inside `_gate`, `WorkflowChaining.Evaluate` iterates to a fixed point:
  1. For each unresolved job in `workflow_job_waits`:
     - Re-reads the job from `LedgerStore.GetJob`. If the job is terminal or `WorkflowDependenciesMet` is already `true`, deletes its `workflow_job_waits` rows.
     - Evaluates every workflow in `DependsOnWorkflows`. If any workflow ended `Failed` or `Cancelled`, records `JobCancelled { JobId, Reason = $"dependency-failed: workflow:{failedRunId}" }` and deletes `workflow_job_waits` in the same `AppendBatch` transaction.
     - If every workflow ended `Succeeded` / `Completed with gaps`, records `JobWorkflowDependenciesMet` (with each workflow's summary and terminal job IDs) and deletes `workflow_job_waits` in the same `AppendBatch` transaction.
  2. For each workflow run with `wait_state = 'Waiting'`:
     - Evaluates every prerequisite job (`LedgerStore.GetJob`) and every prerequisite top-level workflow (`WorkflowChaining.OutcomeOf`).
     - If any prerequisite job is `Failed` or `Cancelled` (`dependency-failed: <job-id>`) or any prerequisite workflow ended `Failed` or `Cancelled` (`dependency-failed: workflow:<run-id>`), updates `wait_state = 'Cancelled'`, `wait_reason = reason`, marks all deferred jobs, pauses, and sub-runs `Cancelled`, clears `watched = 0`, and stops any loop schedule for that run in one SQLite transaction.
     - If every prerequisite job is `Succeeded` and every prerequisite workflow succeeded, updates `wait_state = 'Released'`, invokes `WorkflowProgress.Advance` once to emit initial `JobCreated` events (passing upstream terminal job IDs into `Inherited.After` when desired for preamble context), opens root pauses, and creates root nested runs in the same `AppendBatch` transaction.
  3. Repeats the loop while any job or workflow transitioned in the pass (bounded by the DAG size), so multi-hop transitive cancellations (`W1 → W2 → Job B → W3`) settle in one tick without extra delay.
- **No duplicate releases** — every release writes both the ledger event(s) and the wait-state transition (`DELETE FROM workflow_job_waits` or `UPDATE workflow_runs SET wait_state = 'Released'`) in one SQLite transaction under `WorkflowService._gate` and `LedgerStore._write`. A process restart before commit leaves `Waiting` intact for clean release on restart; a restart after commit sees `Released` / `WorkflowDependenciesMet = true` and performs no second write.

### Preamble context and cancellation

- **`JobWorker.Preamble` (`backend/src/Tutti.Node/Worker/JobWorker.cs`)** — when a job carries `WorkflowResults`, appends `"This job runs after these workflows, which succeeded:"` with each workflow's title, run ID, status, and any terminal job summaries/branches available in `LedgerStore.GetJob`.
- **Cancelling a waiting job or workflow** — cancelling a `Blocked` job via `POST /api/jobs/{id}/cancel` writes `JobCancelRequested` (immediately `Cancelled`), triggers `LedgerStore.ProjectAll` for dependent jobs, wakes `WorkflowService` to cancel dependent workflows, and leaves upstream jobs and workflows untouched. Cancelling a `Blocked` or active workflow via `POST /api/workflows/{id}/stop` (`WorkflowService.StopRun`) marks `wait_state = 'Cancelled'`, cancels all deferred and active steps across its tree, stops any loop schedule, and triggers `WorkflowChaining.Evaluate` to cancel every directly and transitively waiting job and workflow while leaving upstream work untouched.
- **Dependent lookup for confirmation dialogs** — `GET /api/jobs/{id}` and `GET /api/workflows/{id}` expose direct and transitive waiting `Blocked` jobs and `Blocked` workflows (and resolved `Runs after` titles/statuses) so `CancelJobDialog` and the workflow cancel confirmation dialog name every waiting job and workflow before confirmation.

### Web user interface

- **`JobPicker` (`frontend/projects/components/src/lib/job-picker/`)** — extends `JobOption` with optional `kind?: 'job' | 'workflow'` (defaulting to `'job'`). Mixed options render a subtle `Workflow` or `Job` kind label (plus the `workflow` icon for workflows) on both chips and listbox options, match against both title and ID, and apply `.job-picker--invalid` when invalid.
- **`RunStatus` (`frontend/projects/components/src/lib/run-status/`)** — adds `'Blocked'` to `RunStatusValue` with the `clock` icon and `--color-fg-subtle` tone (`.run-status--blocked`). `RUN_FILTERS` in `workflow-list.ts` includes `'Blocked'` alongside `'Running'` and `'Queued'` under the active `Running` filter, and `WorkflowFacts` populates `why` with `"Waiting for “<title>”"` (or `"Waiting for <n> prerequisites"`).
- **`NewJobDialog`, `JobEditorPage`, and `WorkflowPage`** — reuse `tutti-job-picker` under **Runs after**, offering active jobs (`Running`, `Queued`, `Blocked`, plus `Succeeded` on jobs for L2-032 AC5 parity) and active top-level workflows (`hasPendingWork === true`), excluding `Failed`, `Cancelled`, and out-of-scope `LocalOnly` items. Selecting a `LocalOnly` target locks **This computer only** on; selecting any target disables **Schedule for later** with an inline explanation. `JobDetail` and `WorkflowPage` render **Runs after** and **Waiting on it** links to both `/jobs/:id` and `/workflows/:id`. `WorkflowPage` exposes **Cancel workflow** on active or `Blocked` runs with a confirmation dialog naming waiting jobs and workflows.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-325`](../../../specs/L2.md#l2-325-chain-jobs-and-workflows) | [`L1-010`](../../../specs/L1.md#l1-010-job-pipelines) | An owner shall be able to create a job or a workflow run that waits on one or more currently running, queued or blocked jobs or whole workflow runs across all four combinations (job after job, job after workflow, workflow after job, workflow after workflow) and mixed lists, reusing **Runs after** (`dependsOn` for job IDs and `dependsOnWorkflows` for top-level workflow run IDs) and the existing dependency failure rules of L2-032, while preserving unchained behaviour, transitive waits, whole-workflow branch completion, single atomic release, invalid-choice validation, cancellation cascades, and accessible responsive UI. |

## Diagrams

### System context

An owner creates chained jobs and workflows through Tutti on the originating computer, while peer nodes execute released factory jobs over the encrypted mesh without running blocked work prematurely.

![System context — Chain jobs and workflows](diagrams/c4-context.png)

### Containers

The Angular web UI submits `dependsOn` and `dependsOnWorkflows` to the .NET node service, which coordinates the local SQLite database and the replicated job ledger across peers.

![Containers — Chain jobs and workflows](diagrams/c4-container.png)

### Components

Inside the node service, `JobEndpoints` and `WorkflowEndpoints` validate drafts and requests, `JobSubmission` and `WorkflowService` record waits atomically with `LedgerStore` and `WorkflowStore`, and `WorkflowChaining` evaluates whole-workflow completion and transitive cascades.

![Components — Chain jobs and workflows](diagrams/c4-component.png)

### Class structure

`JobDraft`, `JobState`, `JobWorkflowDependenciesMet`, `WorkflowRequest`, `WorkflowRun`, and `WorkflowChaining` share one prerequisite model across jobs and top-level workflow runs.

![Class structure — Chain jobs and workflows](diagrams/class.png)

### Job waiting on a whole workflow

A job referencing a whole workflow starts `Blocked` on every node, waits until every branch and nested run of the workflow finishes, and releases exactly once via `JobWorkflowDependenciesMet` with workflow context for the worker preamble.

![Job waiting on a whole workflow](diagrams/sequence-job-after-workflow.png)

### Workflow waiting on a job and a whole workflow

A chained workflow starts `Blocked` with all cards deferred, validates all prerequisites up front, and releases its initial steps in one atomic transaction once every upstream job and whole workflow succeeds.

![Workflow waiting on a job and a whole workflow](diagrams/sequence-workflow-after-chain.png)

### Failure propagation and cancellation

Upstream failure or owner cancellation cancels directly and transitively waiting jobs and workflows with `dependency-failed` reasons, whereas cancelling a `Blocked` waiter cancels only the waiter and its downstream dependents while leaving upstream work running.

![Failure propagation and cancellation](diagrams/sequence-failure-and-cancel.png)

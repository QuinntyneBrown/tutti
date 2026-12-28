# Add workflows or jobs to workflows and templates

## Overview

A workflow connects steps in dependency order. Previously, a workflow or saved template could contain jobs, a loop and pauses. A *nested workflow* lets an owner add another reusable workflow — chosen from saved templates or recent workflows — as a single step card alongside jobs on the canvas. Embedding a self-contained snapshot of the chosen workflow definition keeps saved templates, runs, copies, schedules, loops and `.workflow.json` files portable and independent of later edits or deletions of the source template. When a run reaches a nested workflow step, the originating computer creates a linked child workflow run, carries predecessor job results into the child's root jobs, waits for the child run to finish and releases downstream steps once it succeeds.

## Description

**Drafting and picker.** `WorkflowPage` adds a `+ Workflow` control beside `+ Job`, `+ Loop` and `+ Pause` for both new workflows and opened templates (and offers `Add a workflow` beside `Add the first job` when the canvas is empty). Activating or dropping `+ Workflow` opens `WorkflowPickerDialog`, which loads saved templates from `/api/workflows/templates` and recent workflows from `/api/workflows`, provides live title filtering and handles loading, empty and error states. Choosing an item loads its reusable definition (`source ?? definition` for a run, `definition` for a template) and embeds it on a `WorkflowCard` with `kind: "workflow"`, `title`, `workflow`, optional `templateId` and optional `workflowValues`. `WorkflowCanvas` renders the card with the workflow icon, step count and live status. The card inspector shows the embedded title and step count, a `Change workflow` action, editable nested parameter bindings with parent token insertion (`{{name}}`, `{{job.name}}`) and the usual `Runs after` dependencies.

**Validation and bounds.** `WorkflowDefinition.Plan(int depth, ref int totalCards)` validates the entire nested tree before touching SQLite or the ledger. Each level permits 1 to 32 cards. Nesting depth is capped at 4 (`depth > 4` is rejected) and total expanded cards across the tree are capped at 128. Nested workflows (`depth > 0`) cannot contain a `Loop`. A `kind: "workflow"` card rejects agent-only fields (`loop`, `generation`, `repository`, `pushBranch`, `emailWhenPaused`), requires a nonblank title up to 200 characters and a valid embedded `workflow`, and keeps `prompt` empty. `WorkflowParameters` validates parent references inside both job/pause prompts and workflow cards' `workflowValues`, validates each binding key against the child workflow's declared parameters and validates nested workflows recursively. At launch or schedule time, `WorkflowParameters.Resolve` expands parent parameters into `workflowValues` and recursively resolves every nested workflow, rejecting missing required inputs or resolved prompts over 65,536 characters.

**Settings propagation and readiness.** Nested workflows inherit `localOnly` (`parent.LocalOnly || child.LocalOnly`), `requiredAgent` (`parent.RequiredAgent ?? child.RequiredAgent`), and `modelTier` (`child.ModelTier ?? parent.ModelTier`, while card-level `card.ModelTier` takes highest precedence, L2-313 AC1). `FactoryDiagnostics.Preview` walks nested workflow cards recursively so readiness checks evaluate every nested agent job (including its effective `modelTier`) and count jobs behind predecessors as dependent. Skipping a workflow card for a single template launch reconnects its predecessors to downstream cards without altering the saved template.

**Storage and execution.** SQLite migration adds `parent_run_id` and `parent_card_id` to `workflow_runs` and creates `workflow_subruns (run_id, card_id, child_run_id, status, deferred)` with `ON DELETE CASCADE` on `workflow_runs(id)` and an index on active states. `WorkflowRun` exposes `subRuns`, `parentRunId` and `parentCardId`. `WorkflowStore.Recent()` lists top-level runs (`parent_run_id IS NULL`) while incorporating active sub-run states into each top-level run's status, pause indicator, review indicator and job count. `WorkflowStore.Get(id)` loads any parent or child run directly, refreshes sub-run live statuses from their child runs and merges them into `WorkflowRun.Status` and `HasPendingWork`. `ArtifactEndpoints` collects artifacts recursively across child runs.

**Progress and lifecycle.** `WorkflowProgress.Advance` treats a `kind: "workflow"` card as deferred until all predecessors succeed. When predecessors succeed (or none exist), `WorkflowService` creates the child `WorkflowRun` (and any root nested runs recursively) inside the same `LocalLedger.RecordBatch` transaction as its initial `JobCreated` events, forwarding nearest predecessor job IDs to the child's root jobs. Downstream cards remain deferred until the child run reaches `Succeeded` with `!HasPendingWork`, at which point they receive the child's terminal leaf job IDs (capped at `JobDraftParser.MaxDependencies`). If any predecessor or the child run reaches `Failed` or `Cancelled`, waiting descendants are marked `Cancelled` without starting child work, while independent branches continue. `WorkflowService.Tick()` and `Continue`/`Decide` mark workflow progress dirty so parents advance immediately across pauses, task reviews, job completions and node restarts.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-261](../../../specs/L2.md#l2-261-nested-workflows) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to add reusable workflows alongside jobs inside any workflow or saved template, connect them in dependency order, supply or wire their inputs and follow linked child runs to completion. |
| [L2-090](../../../specs/L2.md#l2-090-visual-workflows) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner builds a directed graph of jobs and optional pauses (L2-257). Starting a run creates regular jobs under L2-020 and L2-032. Keep the workflow on the originating computer and replicate its jobs unless the owner chooses this computer only (L2-260). |
| [L2-091](../../../specs/L2.md#l2-091-workflow-templates) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to save a workflow as a template on this computer, reuse and edit it, and remove it independently of any runs. |
| [L2-313](../../../specs/L2.md#l2-313-select-a-model-tier-on-a-workflow-and-its-steps) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Workflows and job/loop cards accept optional `modelTier`, propagate parent tiers into nested workflows with card > child > parent precedence, and evaluate tier readiness in `FactoryDiagnostics.Preview`. |

## Diagrams

The owner composes workflows and templates from jobs and reusable workflows inside Tutti.

![Nested workflows context](diagrams/c4-context.png)

The originating node stores parent and child runs in SQLite and replicates only released factory jobs to peers.

![Nested workflows containers](diagrams/c4-container.png)

Workflow validation, parameter resolution, progress advancement and child run storage collaborate on the originating node.

![Nested workflows components](diagrams/c4-component.png)

`WorkflowCard` embeds an optional `WorkflowDefinition` and `WorkflowParameterValue` bindings, while `WorkflowRun` tracks `WorkflowSubRun` records linked to child runs.

![Nested workflow structure](diagrams/class.png)

Adding a workflow loads saved templates and recent workflows without starting execution, embedding the chosen definition on the canvas.

![Composing a nested workflow](diagrams/sequence-compose.png)

Starting and advancing a run creates child runs atomically in dependency order and releases downstream steps once each child succeeds.

![Running a nested workflow](diagrams/sequence-run.png)

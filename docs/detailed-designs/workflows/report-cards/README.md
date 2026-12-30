# Workflow report cards

## Overview

The computer coordinating the run owns its report. The [report cards page](../../../mocks/pages/report-cards/default.html) shows active runs before recent outcomes.

## Description

Register the root inside the run transaction. Publish a local JSON artifact immediately after commit. Persist its identity and next deadline so a restart can catch up. Recheck terminal transitions on ledger changes and refresh after resume. A failed write leaves the previous version readable and the deadline outstanding.

Count each distinct job once, including generated tasks and children. Separate successes, failures and cancellations from outstanding jobs. Include deferred nested jobs in the unassigned count and keep failures from replaced attempts. Keep work with no assigned worker in its own row. Include idle machines and retain last known versions when a machine disappears. Grade failed runs F, cancellations or ongoing failures D, pauses and required decisions C, version differences, connectivity concerns or gaps B, healthy runs A. Use bounded recommendations. Show a stale warning when an active snapshot is over six minutes old.

The worker already files a numbered issue. Exchange only a job identifier and issue number over the factory mesh. Check both endpoints against the failed job. Missing replies leave the reference unconfirmed. Never copy logs or issue content into reports. Allow paired tablets to read the same snapshots without granting issue store access.

### Report navigation (L2-335 AC7)

Each row links to `/report-cards/:id` within the current desktop or tablet shell. Resolve the ID against each new snapshot so reordering never changes the selected run. Keep the previous snapshot on request failure. After a successful read with no match show an unavailable message and a list link. No new authorization or storage path is needed.

The progress bar divides completed, failed, cancelled and outstanding work by their sum. Leave an empty track for zero jobs. The [detail](../../../mocks/pages/report-cards/detail.html) shows all counts in text, then failure references, machines and available controls. Stack the two panels at narrow widths. Returning to the list destroys the editor.

### Saved workflows and upgrades

Use a storage-only JSON contract for generated tasks. Accept the historical task-level `kind` without assigning it, writing it back, or changing the strict workflow input contract. Read existing rows in place, including databases already migrated for L2-309.

Discover unregistered root IDs directly. Load each tree independently and adopt only active runs. Keep unreadable candidates eligible for retry. A failed read must leave the last published snapshot, artifact ID and due time intact. Isolate owner controls per card. Suppress repeated diagnostics for the same broken root and log only the ID and a safe field label. Retry on a later tick without submitting jobs.

### Job controls and workflow restart

[Restart](../../../mocks/pages/report-cards/restart.html) opens a confirmation form. Live job rows use existing cancellation and scoped resume operations. Keep these controls out of the JSON download. Accept a restart only for a root run on the starting node, via the owner group and paired tablet allowlist. Identify each request with a unique key. Keep pending restarts visible even when a run ages out of the ten recent cards.

Persist the request before stopping the run. Drain all running jobs before submitting the optional local-only prerequisite. Commit its ID and the waiting state with the ledger event. A whole-word Tutti match or explicit checkbox requires a verified publication on Tutti main and a running version strictly greater than the captured baseline. A local job cannot become a dependency in a replicated draft, so the coordinator withholds the entire graph until success. Cancellation closes the gate permanently for that request. A failure allows a new request.

Use the original resolved definition and source. Commit the new run ID and released state in the same transaction. Serialize restart, cancellation and scheduler decisions with workflow operations. Never include owner messages in report metadata.

## Requirements

| Requirement | Parent | Behaviour |
|---|---|---|
| [L2-335](../../../specs/L2.md#l2-335-workflow-report-cards) | L1-026 | Workflow report cards |
| [L2-334](../../../specs/L2.md#l2-334-job-failure-issues) | L1-017 | Job failure issues |
| [L2-336](../../../specs/L2.md#l2-336-report-card-restarts) | L1-026 | Report card restarts |

## Diagrams

### Context

An owner follows a run from either device.

![context](context.png) · [Source](context.puml)

### Container

Workers confirm references to the initiating node.

![container](container.png) · [Source](container.puml)

### Component

Publication combines ledger and presence data.

![component](component.png) · [Source](component.puml)

### Class

Each snapshot groups machines and failure references.

![class](class.png) · [Source](class.puml)

### Publish

Start and periodic refresh use one artifact identity.

![publish](publish.png) · [Source](publish.puml)

### Failure

The coordinator accepts a reference only from the worker.

![failure](failure.png) · [Source](failure.puml)

### Read

Readers keep the last snapshot when a refresh fails.

![read](read.png) · [Source](read.puml)

### Restart

The scheduler uses the durable state after every process restart.

![Restart](restart.png) · [Source](restart.puml)

### Job actions

Cancel active jobs and resume eligible replacements through existing owner actions.

![Controls](controls.png) · [Source](controls.puml)

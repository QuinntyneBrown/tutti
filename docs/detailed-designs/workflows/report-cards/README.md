# Workflow report cards

## Overview

The computer coordinating the run owns its report. The [report cards page](../../../mocks/pages/report-cards/default.html) shows active runs before recent outcomes.

## Description

Register the root inside the run transaction. Publish a local JSON artifact immediately after commit. Persist its identity and next deadline so a restart can catch up. Recheck terminal transitions on ledger changes and refresh after resume. A failed write leaves the previous version readable and the deadline outstanding.

Count each distinct job once, including generated tasks and children. Separate successes, failures and cancellations from outstanding jobs. Include deferred nested jobs in the unassigned count and keep failures from replaced attempts. Keep work with no assigned worker in its own row. Include idle machines and retain last known versions when a machine disappears. Grade failed runs F, cancellations or ongoing failures D, pauses and required decisions C, version differences, connectivity concerns or gaps B, healthy runs A. Use bounded recommendations. Show a stale warning when an active snapshot is over six minutes old.

The worker already files a numbered issue. Exchange only a job identifier and issue number over the factory mesh. Check both endpoints against the failed job. Missing replies leave the reference unconfirmed. Never copy logs or issue content into reports. Allow paired tablets to read the same snapshots without granting issue store access.

## Requirements

| Requirement | Parent | Behaviour |
|---|---|---|
| [L2-335](../../../specs/L2.md#l2-335-workflow-report-cards) | L1-026 | Workflow report cards |
| [L2-334](../../../specs/L2.md#l2-334-job-failure-issues) | L1-017 | Job failure issues |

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

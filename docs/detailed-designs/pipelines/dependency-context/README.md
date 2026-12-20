# Dependency context

## Overview

In a pipeline each stage builds on the one before. Implement needs the design that design wrote, and review needs the branch that implement pushed. So when a job that waits on others starts, its agent is told who those jobs were and what they produced. The person who queues a pipeline picks the earlier stages by title, not by pasting job IDs.

- **dependency** — a job in the draft's `dependsOn` ([Job dependencies](../dependencies/README.md))
- **dependency context** — the part of the preamble that lists each dependency's ID, title, branch and summary
- **job picker** — the Runs after field in New job: chips for the picked jobs and a search list of the others

## Description

- **Preamble** (`JobWorker.Preamble(job, workspace, dependencies)`) — after the standard preamble (L2-030) and before `Task:`, a job with dependencies gets "This job runs after these jobs, which succeeded:" and one entry per dependency, in `dependsOn` order: `- Job <id> ("<title>")`, `  Branch: <branch>` and `  Summary: <summary>` (L2-032 AC5). A missing branch or summary reads `none`; a summary over several lines is indented under its entry. The job only reaches `Queued`, and so only starts, when every dependency is `Succeeded` with its result in the ledger, so `RunAsync` reads each one from `LedgerStore.GetJob` on the node that claimed the job. No extra mesh message is needed.
- **Job picker** (`JobPicker` in `@tutti/components`) — the Tag input's box with title chips (body face, not mono: titles are prose), each with a × "Remove <title>", and a `role="combobox"` search field. Typing lists, on the Menu surface, up to 8 jobs whose title contains the text (case-insensitive), with their status, leaving out those already picked; "No matching jobs" when none do. Down and Up move the active option, Enter or a click picks it and clears the search, Escape closes the list without closing the dialog, and Backspace in an empty field removes the last chip. The value is the picked job IDs.
- **New job** (`NewJobDialog`) — **Runs after** (optional, help "The job stays blocked until these succeed.") sits after Required capabilities, as in Magic Patterns NewJobDialog. It offers every job in `JobsStore` that has not `Failed` or been `Cancelled`, because a job that waits on one of those would be cancelled as soon as it is queued. The picked IDs live in `JobDraftStore.dependsOn`, so they survive closing and reopening the dialog, and they are sent as `dependsOn` only when there are some. A `400` with `errors.dependsOn` (`unknown-dependency`, `dependency-cycle`) shows under the field (L2-037 AC3).
- **Detail drawer** — "Runs after" and "Waiting on it" already list a job's dependencies and dependents, with links ([026](../../../issues/026-job-detail-drawer.md)); this slice adds nothing there.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-032`](../../../specs/L2.md#l2-032-job-dependencies) | [`L1-010`](../../../specs/L1.md#l1-010-job-pipelines) | AC5: B's preamble includes each dependency's job ID, title, result summary and branch. |
| [`L2-037`](../../../specs/L2.md#l2-037-new-job-dialog) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | Dependencies are picked with a searchable job picker; their field errors show next to the field (AC3). |

## Diagrams

### Class structure

The worker reads dependency results from the store; the dialog uses the library picker.

![Class structure — Dependency context](diagrams/class.png)

### A stage starts

The agent's prompt carries the results of the jobs it ran after.

![A stage starts — Dependency context](diagrams/sequence-preamble.png)

### Picking what a job runs after

The picker searches the jobs this computer knows and sends their IDs.

![Picking what a job runs after — Dependency context](diagrams/sequence-picker.png)

## Tests

- `backend/tests/Tutti.Acceptance/DependencyContextTests.cs` — AC5: the agent's prompt holds both dependencies' entries, before the task.
- `frontend/projects/components/src/lib/job-picker/job-picker.spec.ts` — chips, combobox attributes, filtering, keyboard and mouse picking, removal, disabled.
- `frontend/projects/tutti/src/app/jobs/new-job-dialog/new-job-dialog.spec.ts` — Runs after offers only non-failed jobs, sends `dependsOn` and shows the API's `dependsOn` error.

## Design sources

- Magic Patterns "Tutti Peer Network Branding", NewJobDialog: Runs after with title chips and a listbox.
- Mocks: `docs/mocks/dialogs/new-job/*`. Design system: [Job picker](../../../design-system/components/job-picker.html).

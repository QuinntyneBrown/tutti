# 403 — Chain jobs and workflows

**Status:** Completed · **Type:** Slice · **Journey:** J12 · **Effort:** 3 days

## Goal

Let owners create a job or workflow that waits on one or more currently running, queued or blocked jobs or whole workflows (all four combinations), reusing **Runs after** and existing dependency failure rules while preserving unchained behaviour.

## Requirements

- [L2-325](../specs/L2.md#l2-325-chain-jobs-and-workflows) — Chain jobs and workflows (AC1–AC8)
- Preserves [L2-032](../specs/L2.md#l2-032-job-dependencies), [L2-037](../specs/L2.md#l2-037-new-job-dialog), [L2-038](../specs/L2.md#l2-038-job-detail-drawer) and [L2-090](../specs/L2.md#l2-090-visual-workflows) for unchained work and existing job-to-job dependencies.

## Design

- Detailed design: [Chain jobs and workflows](../detailed-designs/pipelines/chaining/README.md)
- Magic Patterns: *Tutti Peer Network Branding* → *Tutti App* → [Chaining · 403](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=g9xtBdqWouN4CV8xJRSSgs)
- HTML mocks: `docs/mocks/dialogs/new-job/chaining.html`, `docs/mocks/dialogs/new-job/chaining-invalid.html`, `docs/mocks/dialogs/cancel-job/chaining-cascade.html`, `docs/mocks/pages/job/waiting-on-workflow.html`, `docs/mocks/pages/workflows/runs-after.html`, `docs/mocks/pages/workflows/blocked.html`, `docs/mocks/pages/workflows/cancel-blocked.html`, `docs/mocks/pages/workflows/dependency-cancelled.html`, `docs/mocks/pages/workflows-page/blocked-runs.html`
- Design system: [`docs/design-system/components/job-picker.html`](../design-system/components/job-picker.html), [`docs/design-system/components/run-status.html`](../design-system/components/run-status.html), [`docs/design-system/patterns/forms.html`](../design-system/patterns/forms.html#chaining)

## Depends on

- [059 — Job dependencies](059-job-dependencies.md)
- [060 — Dependency results downstream and the dependency picker](060-pipeline-context-and-picker.md)
- [165 — Build and run a visual workflow](165-visual-workflows.md)
- [280 — Add workflows or jobs to workflows and templates](280-nested-workflows.md)
- [321 — Find workflows and runs in tabs and tables](321-workflows-tabs-and-tables.md)

## Scope

- All four chaining combinations (job → job, job → whole workflow, workflow → job, workflow → whole workflow) plus mixed job + workflow **Runs after** lists.
- Waiting on running, queued or blocked jobs and active whole workflows (including paused, awaiting review, multi-branch, generated-task, repairing and nested workflow runs) with no premature starts and no duplicate releases.
- Transitive waits across any mix of jobs and workflows, existing dependency failure and cancellation cascades (`dependency-failed: <job-id>` / `dependency-failed: workflow:<run-id>`), and cancellation of both waiting and upstream work.
- Validation of invalid choices (unknown IDs, nested child runs, failed/cancelled targets, cycles across jobs and workflows, `LocalOnly` scope mismatches, follow-up/schedule conflicts, client token restrictions).
- UI reuse of **Runs after** (`tutti-job-picker`) in New job, Job editor and Workflow editor, `Blocked` status in `tutti-run-status` and the Workflows list, `Runs after` / `Waiting on it` cross-links on Job and Workflow pages, and Cancel dialogs naming waiting jobs and workflows.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Issues [059](059-job-dependencies.md) and [060](060-pipeline-context-and-picker.md) cover only job-to-job dependencies (`dependsOn`). This slice extends **Runs after** to whole workflow runs and to newly launched workflows without changing unchained behaviour or breaking existing job-to-job contracts.
- **Runs after** targets live job IDs and live top-level workflow run IDs; it is a launch/run setting and is never saved inside reusable templates or exported workflow files.
- All eight definition-of-done steps apply. Backend acceptance coverage lives in `WorkflowChainingTests.cs`, and frontend coverage lives in `chaining.spec.ts` in the app and browser suites.

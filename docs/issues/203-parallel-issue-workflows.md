# 203 — Run a dependency graph from several epics

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

Run a saved template against several epics. Each open issue starts as soon as its own prerequisites and a worker are available.

## Requirements

- [L2-093 — Jobs from workflow tasks](../specs/L2.md#l2-093-jobs-from-workflow-tasks)

## Design

- [Detailed design](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A — existing generator controls and job views are unchanged.
- [x] 4. HTML mocks match the design (UI) — N/A — existing generator controls and job views are unchanged.
- [x] 5. Design system updated (UI) — N/A — existing generator controls and job views are unchanged.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The issue planner is an opt-in output contract. The ordinary 20-task generator and the 32-card editor retain their limits. The example template selects all open slices or specified epics and expands prerequisites across epic boundaries.


## Verification

The workflow and file acceptance tests cover automatic and reviewed graphs, rejected cycles and missing IDs, failure propagation, expanded byte limits and the 111-issue case. The portable planner tests check epic selection, open prerequisites and invalid metadata. Against the RIMLIGHT backlog the planner produced 111 slices with 216 direct edges. The full test command passed with six processors available to .NET. Thirteen opt-in integration tests were skipped.

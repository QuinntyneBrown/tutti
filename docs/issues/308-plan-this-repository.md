# 308 — Let Parallel Epics plan the issues in this repository

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Tutti can plan its own epics, including this one, without editing unrelated issues first.

## Requirements

- [L2-093 AC16](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Acceptance criteria

1. Given issues typed Bug or Operations, when the planner runs, then treat them as work items like slices.
2. Given an unknown type or an unreadable dependency line on an issue outside the selection and its prerequisites, then ignore it. Inside, name the file and the problem.
3. Given epic 291, when the planner runs on this repository, then return its open slices with the prerequisites listed in each file.
4. Regenerate the downloadable workflow and keep its existing tests passing.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, planner script only
- [x] 4. HTML mocks match the design (UI) — N/A, planner script only
- [x] 5. Design system updated (UI) — N/A, planner script only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- `docs/workflows/parallel-epics.mjs` accepts only `epic` and `slice`, and checks every numbered file before applying the selection. On this folder it stops with `Check type in docs/issues/186-reciprocal-presence.md`, whatever epic is chosen. With the Bug and Operations files left out, it next stops at the dependency line in `213-cupola-numeric-field.md`, although that issue is completed.

## Result

The planner now returns the 17 slices of epic 291 with the prerequisites listed in each file. `tests/parallel-epics.test.mjs` runs it against this folder with the slices reopened, so the check keeps its meaning as they finish.

No sequence changed, so the design is text only. No screen changed.

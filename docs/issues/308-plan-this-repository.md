# 308 — Let Parallel Epics plan the issues in this repository

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Tutti can plan its own epics, including this one, without editing unrelated issues first.

## Requirements

- To be added (L2-NNN)
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md) — to be updated

## Acceptance criteria

1. Given issues typed Bug or Operations, when the planner runs, then treat them as work items like slices.
2. Given an unknown type or an unreadable dependency line on an issue outside the selection and its prerequisites, then ignore it. Inside, name the file and the problem.
3. Given epic 291, when the planner runs on this repository, then return its open slices with the prerequisites listed in each file.
4. Regenerate the downloadable workflow and keep its existing tests passing.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, planner script only
- [ ] 4. HTML mocks match the design (UI) — N/A, planner script only
- [ ] 5. Design system updated (UI) — N/A, planner script only
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- `docs/workflows/parallel-epics.mjs` accepts only `epic` and `slice`, and checks every numbered file before applying the selection. On this folder it stops with `Check type in docs/issues/186-reciprocal-presence.md`, whatever epic is chosen. With the Bug and Operations files left out, it next stops at the dependency line in `213-cupola-numeric-field.md`, although that issue is completed.

# 535 — Require named skills, test rules and visual parity in Software Development

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 day

## Goal

Software Development names the skill for each kind of work, documents every user journey, applies strict test rules and ends only after designs, mocks and implementation match.

## Requirements

- [L2-113 AC14–AC18](../specs/L2.md) — Mandatory skills, journeys, test rules and visual parity

## Design

- [Detailed design](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A, workflow instructions only)
- [x] 4. HTML mocks match the design (N/A, workflow instructions only)
- [x] 5. Design system updated (N/A, workflow instructions only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

A step connected to a task generator starts when the list is ready, before the generated jobs finish. The generator is therefore the only step of a nested workflow, and visual parity runs after that workflow.

The parity workflow is a copy of the owner's saved **visual parity** template. The copy leaves out `externalOnly`, which conflicts with local runs and never starts on a single computer, and the model tiers, which not every computer offers. Later edits to the saved template do not change the copy.

Tutti queues at most 20 implementation issues per run. The planning step sizes issues to fit and reports any remainder.

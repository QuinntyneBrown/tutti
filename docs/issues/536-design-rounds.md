# 536 — Research similar apps and improve the design over ten rounds

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 day

## Goal

Software Development studies the best similar apps, then improves its initial design, logo and wordmark over ten rounds before anything is built from it.

## Requirements

- [L2-113 AC19–AC21](../specs/L2.md) — Design research, ten rounds and design lock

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

The owner asked for a design and user experience ten times better than the best similar apps. The jobs treat that as the goal. The evidence is a rubric score, step counts for the main journeys and side-by-side renders.

A repeat loop runs on a timer and is not allowed inside a nested workflow. Ten connected steps give a fixed count, a fresh agent per round and a resume point after a failure.

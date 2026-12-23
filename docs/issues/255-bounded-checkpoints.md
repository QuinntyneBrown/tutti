# 255 — Limit publication jobs to five minutes

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Run small reliability improvements with one bounded agent attempt per workflow card.

## Requirements

- [L2-113](../specs/L2.md) — AC8, bounded publication

## Design

- [Detailed design](../detailed-designs/workflows/run-workflow/README.md)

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

Steps 3–5 are N/A. The existing prompt field carries the policy with no change to screens or controls.

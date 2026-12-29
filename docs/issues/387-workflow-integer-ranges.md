# 387 — Reject invalid experiment limits before dispatch

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Check numeric workflow parameters before creating a run so the owner can correct a bad limit without losing an attempt.

## Requirements

- [L2-094 AC7](../specs/L2.md#l2-094-workflow-parameters)

## Design

- [Detailed design](../detailed-designs/workflows/workflow-parameters/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A. No screens, controls or styles change.
- [x] 4. HTML mocks match the design — N/A. No screens, controls or styles change.
- [x] 5. Design system updated — N/A. No screens, controls or styles change.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Job 6ada3b73 started with MaxRounds=100 despite the 0–10 hint. Keep zero as measurement only and enforce the existing limits for all four numeric experiment settings.

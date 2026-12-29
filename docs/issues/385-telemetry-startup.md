# 385 — Isolate simulated attempts from worker startup recovery

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 1 day

## Goal

Keep telemetry checks deterministic when the worker starts under load.

## Requirements

- [L2-240 AC3](../specs/L2.md#l2-240-report-current-work-timing-and-results)

## Design

- [Detailed design](../detailed-designs/telemetry/observe-and-command/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. Existing L1-030 and L2-240 AC3 reviewed. No requirement changes.
- [x] 2. J17 reviewed. No change to the diagnostic journey.
- [x] 3. Magic Patterns design confirmed — N/A. No screens, controls or styles change.
- [x] 4. HTML mocks match the design — N/A. No screens, controls or styles change.
- [x] 5. Design system updated — N/A. No screens, controls or styles change.
- [x] 6. Existing work sampling design reviewed. Only test setup changes.
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Two push checks and a parallel reproduction lost an active attempt to startup recovery. The isolated check passed 12 times. Existing L1-030, L2-240, J17 and sequence 240 remain accurate. This fixture-only fix changes no product behavior.

# 486 — Continue useful work through recoverable failures

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 2 days

## Goal

Keep independent work moving when evidence is incomplete. Give retries usable context and report exactly what remains unverified.

## Requirements

- [L2-350](../specs/L2.md#l2-350-continue-useful-work-during-recovery)

## Design

- [Detailed design](../detailed-designs/workflows/attempt-recovery/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A, execution guidance only)
- [x] 4. HTML mocks match the design (N/A, execution guidance only)
- [x] 5. Design system updated (N/A, execution guidance only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

43 workflow failures included 31 reported blockers, five input failures, four checkout failures, two agent errors and one interruption. Seven diagnoses failed. See #432, #434, #435, #480 and #484. Preserve existing retry and publication rules.

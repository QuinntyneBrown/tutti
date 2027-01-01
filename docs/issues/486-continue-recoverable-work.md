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

### M5 inventory recovery on 2026-12-31

Job 598bf371-0c75-45b3-8631-1bbe2ada10cd could list public repositories but could not rule out private name collisions. Its successful M5 repair e7f02ab0-2a3d-4d60-95ef-63d90291256b checked owner access, creation scope and the private index. The replacement inventory has SHA-256 40c9f666ca056944ae197a4a8d1e016b42f51a0af6e99e47c85fa51230a30bc1.

On 2027-01-01 the owner connection still returned private results. Three proposed names now exist. The inventory describes the earlier check only. Recheck destinations before any migration. This incident is superseded and requires no worker change or replay.

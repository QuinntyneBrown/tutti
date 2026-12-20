# 055 — Retry failed and cancelled jobs

**Status:** Completed · **Type:** Slice · **Journey:** J11 · **Effort:** 1.5 days

Epic: [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md)

## Goal

A failed or cancelled job can be rerun as a new job linked to the original with `retryOf`.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry (AC3)
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC3)

## Design

- [Retry failed and cancelled jobs](../detailed-designs/lifecycle/retry/README.md)

## Depends on

- [054 — Cancel jobs across the factory](054-cancel-jobs.md)

## Scope

- `POST /api/jobs/{id}/retry`; Retry button and toast.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-027 AC3; L2-038 AC3 for Retry visibility.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Tests: `backend/tests/Tutti.Acceptance/RetryJobTests.cs`; `job-detail.spec.ts` "Retry".

# 054 — Cancel jobs across the factory

**Status:** Completed · **Type:** Slice · **Journey:** J11 · **Effort:** 3.5 days

Epic: [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md)

## Goal

Cancelling a queued or running job from any node stops it everywhere within 7 s and leaves no agent process behind.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry (AC1, AC2, AC4)
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC5)

## Design

- [Cancel jobs across the factory](../detailed-designs/lifecycle/cancel/README.md)
- Mocks: `docs/mocks/dialogs/cancel-job`
- Mocks: `docs/mocks/dialogs/job-detail (cancelling state)`

## Depends on

- [050 — Claim protocol](050-claim-protocol.md)
- [026 — Job detail drawer](026-job-detail-drawer.md)

## Scope

- `POST /api/jobs/{id}/cancel`; `CancelRequest` to the running node; graceful then forced process-tree kill after 5 s.
- Cancel dialog (default, busy, failed) and drawer button.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-027 AC1, AC2, AC4; L2-038 AC5.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — MP JobDetailDrawer (Cancel job, Cancelling…) and CancelJobDialog already cover it
- [x] 4. HTML mocks match the design (UI) — `dialogs/cancel-job` (default, busy, failed) and `dialogs/job-detail/cancelling` match
- [x] 5. Design system updated (UI) — dialog, drawer and button pages already show it; the `square` icon added to @tutti/components
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The cancel reaches the running node as a replicated `JobCancelRequested` ledger event; a separate `CancelRequest` directed message was not needed.
- The MP dialog's sentence about jobs that wait on this one was left out until 059 cancelled them with it (L2-032); 059 added it.
- Tests: `backend/tests/Tutti.Acceptance/CancelJobTests.cs`; `job-detail.spec.ts` "Cancel job".

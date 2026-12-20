# 056 — Lease, heartbeat and requeue

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 4 days

Epic: [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md)

## Goal

A running job whose node stops sending heartbeats for 20 s is requeued exactly once, or failed on its last attempt, and the stale node drops its result when it returns.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — Lease and job heartbeat (AC1-AC4)

## Design

- [Lease, heartbeat and requeue](../detailed-designs/lifecycle/lease/README.md)

## Depends on

- [050 — Claim protocol](050-claim-protocol.md)

## Scope

- `JobHeartbeat` every 5 s; lease expiry; lowest-node-ID requeuer with deterministic dedup.
- Self-check that stops a superseded local run within 5 s.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-025 AC1-AC4.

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

- No visible change: the drawer already shows "Back in the queue · lease-expired" and hides heartbeats.
- Tests: `backend/tests/Tutti.Acceptance/LeaseTests.cs`.

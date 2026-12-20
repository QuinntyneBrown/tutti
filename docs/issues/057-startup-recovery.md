# 057 — Recover interrupted jobs at start-up

**Status:** Open · **Claimed by:** stream B · **Type:** Slice · **Journey:** J14 · **Effort:** 1.5 days

Epic: [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md)

## Goal

A node that restarts after a crash requeues or fails the jobs it was running before it claims anything new.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-026](../specs/L2.md#l2-026-recover-interrupted-jobs-at-start-up) — Recover interrupted jobs at start-up (AC1-AC2)

## Design

- Detailed design to write: `docs/detailed-designs/lifecycle/startup-recovery/README.md`

## Depends on

- [056 — Lease, heartbeat and requeue](056-lease-and-heartbeat.md)

## Scope

- Start-up recovery step before the worker starts.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-026 AC1-AC2.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

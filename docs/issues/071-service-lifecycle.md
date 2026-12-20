# 071 — Service lifecycle: single instance and graceful stop

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 3 days

Epic: [070 — Node service and installation](070-epic-node-service.md)

## Goal

A second instance exits at once, and a stop request stops claiming, sends `Leave`, requeues or finishes jobs within 30 s and exits cleanly.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle (AC2-AC3)

## Design

- Detailed design: [`docs/detailed-designs/service/lifecycle/README.md`](../detailed-designs/service/lifecycle/README.md)

## Depends on

- [056 — Lease, heartbeat and requeue](056-lease-and-heartbeat.md)

## Scope

- Per-user instance lock; `IHostApplicationLifetime` shutdown sequence with configurable grace.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-041 AC2-AC3.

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

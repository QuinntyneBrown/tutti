# 006 — Local durable storage and node identity

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 3 days

Epic: [003 — Node foundation (walking skeleton)](003-epic-node-foundation.md)

## Goal

The node keeps a stable node ID and name and its settings in a SQLite database (WAL) in the per-user app-data folder, and reports clearly when storage is broken.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-018](../specs/L2.md#l2-018-local-durable-storage) — Local durable storage (AC2-AC3; AC1 lands with slice 011)

## Design

- [Detailed design](../detailed-designs/node-host/local-storage/README.md)

## Depends on

- [004 — Scaffold the node solution and test harness](004-scaffold-node-solution.md)

## Scope

- Per-OS app-data path resolver behind an interface; schema migrations run at start-up.
- Node identity (UUID v4) and default node name (computer name) created once and kept.
- Minimal `GET /api/health` with the `storage` component; the node does not join the mesh when storage is unhealthy.

## Out of scope

- Ledger tables (slice 010).
- Mesh and agent health components (slice 077).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-018 AC2: restart keeps node ID and name.
- L2-018 AC3: unopenable database gives `storage: unhealthy` and a logged path.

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

- `TestNode` (tests/Tutti.Acceptance/Support) gives every acceptance test its own temporary data folder, so tests never write to the real app-data folder.
- `GET /api/node` returns `{ nodeId, name }` now; slice 014 extends it with agent probes.

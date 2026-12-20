# 051 — Computers strip

**Status:** Completed · **Type:** Slice · **Journey:** J13 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

The factory page shows this computer and every peer with status, OS, agent versions, slots in use, accepting state, current jobs and last seen time, updating live.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-039](../specs/L2.md#l2-039-computers-panel) — Computers panel (AC1-AC4)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/computers-strip/README.md`](../detailed-designs/web-ui/computers-strip/README.md)
- Magic Patterns: Tutti App design, Factory screen, `NetworkRing` and `ComputerRow`
- Mocks: `docs/mocks/pages/factory (computers strip)`

## Depends on

- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)
- [033 — Protocol versioning and incompatible peers](033-protocol-versioning.md)
- [022 — Client real-time service and stores](022-client-realtime-service.md)

## Scope

- Peer card, node pill and slot meter from the design system.
- Offline "Last seen" relative time and incompatible message.
- Update L2-039 to the single-page design.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-039 AC1-AC3.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: completed. `PeersStore` reads `GET /api/peers` and reloads on the `peers` scope; `peerComputerOf` words each peer; the Computers panel shows them on the ring and in the table. Acceptance tests in `factory-page.spec.ts` ("Computers panel › with peers", AC1-AC4), written first and failing with only this computer shown; unit tests in `job-view.spec.ts`.
- Peers are now named everywhere a node id was shown (jobs list, Activity, toasts, job detail).
- Magic Patterns is the design (`NetworkRing`, `ComputerRow`); the mocks in `docs/mocks/pages/factory` and the design system `computers-table` page already show the peer states, and the incompatible copy follows them and L2-039 AC3. No design-system change was needed.
- Not done here: the expanded row (OS, agent versions) and peer CPU and latency, which announcements don't carry yet. L2-039 says so.
- A suspect peer adds "· not heard from for 9 s" in the warning tone; MP has no suspect row, so the wording is ours.

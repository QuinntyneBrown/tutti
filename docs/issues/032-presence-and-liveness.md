# 032 — Presence announcements and peer liveness

**Status:** Completed · **Type:** Slice · **Journey:** J13 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

Nodes in the same factory find each other within 5 s and track each peer as online, suspect or offline, with load and capabilities from its announcements.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-008](../specs/L2.md#l2-008-multicast-presence-announcements) — Multicast presence announcements (AC1-AC4)
- [L2-009](../specs/L2.md#l2-009-peer-liveness) — Peer liveness (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/presence/README.md`

## Depends on

- [030 — Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md)

## Scope

- `Announce` every 2 s ± 250 ms carrying identity, endpoint, capabilities, slots, accepting and digest placeholder.
- Peer table with liveness from `TimeProvider`; `Leave` marks offline at once.
- `GET /api/peers` and the `peers` SSE scope.

## Out of scope

- Peers UI (slice 051).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-008 AC1-AC4 and L2-009 AC1-AC3 in the simulated network.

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

- `CurrentFactory` (`backend/src/Tutti.Node/Factory`) holds the membership; 038/039 set and persist it, tests call `TestNode.JoinFactory`.
- `GET /api/peers` returns `nodeId`, `name`, `status`, `address`, `port`, `protocolVersion`, `capabilities`, `totalSlots`, `freeSlots`, `accepting`, `runningJobs`, `lastSeen`, `clockSkew` (camelCase, status lower-case).
- `JobWorker.RunningJobIds` added for the announcement; `SimulatedNetwork.DeliveredTo(name)` added for tests.

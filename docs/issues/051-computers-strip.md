# 051 — Computers strip

**Status:** Open · **Claimed by:** stream C · **Type:** Slice · **Journey:** J13 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

The factory page shows this computer and every peer with status, OS, agent versions, slots in use, accepting state, current jobs and last seen time, updating live.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-039](../specs/L2.md#l2-039-computers-panel) — Computers panel (AC1-AC4)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/computers-strip/README.md`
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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

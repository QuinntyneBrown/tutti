# 051 — Computers strip

**Status:** Open · **Type:** Slice · **Journey:** J13 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

The factory page shows this computer and every peer with status, OS, agent versions, slots in use, accepting state, current jobs and last seen time, updating live.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-036 — Peers page (AC1-AC3, adapted to the strip of peer cards)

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
- Update L2-036 to the single-page design.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-036 AC1-AC3.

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

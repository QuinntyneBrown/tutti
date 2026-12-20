# 042 — Rotate the factory secret

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J04 · **Effort:** 3.5 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

Any member issues a new secret that reaches every online member within 5 s; the old key stops working after 60 s, and a member that missed it is told to rejoin.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-007](../specs/L2.md#l2-007-rotate-the-factory-secret) — Rotate the factory secret (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/factory/rotate-secret/README.md`

## Depends on

- [039 — Join codes and joining a factory](039-join-codes-and-joining.md)
- [034 — Reliable directed messages](034-reliable-directed-messages.md)

## Scope

- Rotation message sent with the old key over reliable directed messages; key epochs with a 60 s grace period.
- "Factory secret changed" state on the stale node.

## Out of scope

- Settings drawer button (slice 052) and banner (slice 067) reuse this API.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-007 AC1-AC3.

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

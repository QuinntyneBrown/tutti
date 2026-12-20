# 039 — Join codes and joining a factory

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

A member shows a checksummed Crockford base32 join code, and another node that enters it joins and appears online on every member within 5 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-005](../specs/L2.md#l2-005-show-and-use-a-join-code) — Show and use a join code (AC1-AC5)

## Design

- Detailed design to write: `docs/detailed-designs/factory/join-factory/README.md`

## Depends on

- [038 — Create a factory and keep its secret safe](038-create-factory.md)
- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)

## Scope

- Join code encode and decode with checksum; `Cache-Control: no-store`.
- `POST /api/factory/join` with error code `join-code-invalid` and a 5-per-60 s limit (`429` with `Retry-After`).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-005 AC1-AC5 in the simulated network.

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

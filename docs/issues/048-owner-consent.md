# 048 — Owner consent to accept jobs

**Status:** Open · **Claimed by:** stream B · **Type:** Slice · **Journey:** J06 · **Effort:** 2.5 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

A newly joined computer accepts no work until its owner turns accepting on and confirms that peers will run agents with their local credentials.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-049](../specs/L2.md#l2-049-owner-consent-to-run-work) — Owner consent to run work (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/scheduling/owner-consent/README.md`
- Mocks: `docs/mocks/dialogs/accept-jobs`

## Depends on

- [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md)
- [023 — Job board](023-job-board.md)

## Scope

- `accepting: false` by default; first-time consent recorded.
- Accept-jobs dialog in default and busy states, opened from the computers strip and settings.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-049 AC1-AC3.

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

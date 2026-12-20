# 080 — Accessibility audit

**Status:** Open · **Claimed by:** stream C · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

Every state of the factory page passes axe with no serious or critical issues in both themes, works with the keyboard alone, and respects reduced motion.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (AC1, AC2, AC4, AC5)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/accessibility/README.md`
- Mocks: `docs/mocks/all mocks`

## Depends on

- [079 — Responsive layouts](079-responsive-layouts.md)

## Scope

- axe-core in Playwright for every state; keyboard journey tests; reduced-motion styles.
- Fix findings, each in its own commit.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-056 AC1, AC2, AC4, AC5.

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

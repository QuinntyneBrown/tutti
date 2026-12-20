# 080 — Accessibility audit

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

Every state of the factory page passes axe with no serious or critical issues in both themes, works with the keyboard alone, and respects reduced motion.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (AC1, AC2, AC4, AC5)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/accessibility/README.md`](../detailed-designs/web-ui/accessibility/README.md)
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

- [x] 1. L1/L2 requirements added or updated — L2-056 Status line.
- [x] 2. Journeys updated at start — J09; now 100%.
- [x] 3. Magic Patterns design confirmed (UI) — no visual change; the ring's status line and the Activity feed keep the Factory screen's look.
- [x] 4. HTML mocks match the design (UI) — N/A: the mocks draw no scroll areas or ring nodes with labels to change.
- [x] 5. Design system updated (UI) — `components/network-ring.html` (labels), `components/layout.html` (Panel `keyboardScroll`).
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — 17 Playwright tests. axe failed first on `label-content-name-mismatch` (network ring) and `scrollable-region-focusable` (Activity feed), each fixed in its own commit; the reduced-motion test fails with motion allowed (6 long animations).
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

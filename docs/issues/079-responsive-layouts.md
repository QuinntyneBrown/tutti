# 079 — Responsive layouts

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

The factory page, drawers and dialogs work from 320 px to 2560 px as the mocks show, with no page-level horizontal scroll.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-055](../specs/L2.md#l2-055-responsive-layouts) — Responsive layouts (AC1-AC6, adapted to the single page)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/responsive/README.md`](../detailed-designs/web-ui/responsive/README.md)
- Mocks: `docs/mocks/pages/factory`
- Mocks: `docs/mocks/dialogs/job-detail`
- Mocks: `docs/mocks/dialogs/node-settings`
- Mocks: `docs/mocks/dialogs/new-job`

## Depends on

- [051 — Computers strip](051-computers-strip.md)
- [052 — Node settings drawer](052-node-settings-drawer.md)
- [026 — Job detail drawer](026-job-detail-drawer.md)

## Scope

- XS list with status segmented control, SM single column, MD two columns, LG and XL full board.
- Full-screen dialogs under 768 px; detail and output side by side at XL.
- Update L2-055 to the single-page design.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Playwright viewport tests for each breakpoint.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-055 Status line; the ACs already describe the single page.
- [x] 2. Journeys updated at start — J09; now 89%.
- [x] 3. Magic Patterns design confirmed (UI) — the Factory screen's responsive layout in Tutti Peer Network Branding; where MP wraps the status tabs, the spec's sideways scroll wins.
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/pages/factory` and the job-detail, node-settings and new-job dialog mocks.
- [x] 5. Design system updated (UI) — N/A: the breakpoints and layout tokens are already in `foundations/responsive.html` and `_tokens.scss`.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — 18 Playwright tests. The New job dialog test failed first because it measured the dialog mid-animation (fixed by running with reduced motion); the AC3 test fails when the 5:7 grid is removed. The layouts themselves were built in 020, 023, 026, 051 and 083.
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: `npm test` now runs a "Responsive (Playwright)" suite. Run `npm ci` in `frontend/` once to get `@playwright/test`; `npm run e2e` fetches Chromium on first run.

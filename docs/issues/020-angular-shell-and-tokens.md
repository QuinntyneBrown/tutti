# 020 — Angular shell, tokens and theming

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

The factory page frame from the mocks (top bar, brand lockup, layout grid) renders in Angular with the design system's tokens, in light and dark themes.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (theme follows `prefers-color-scheme`)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/app-shell/README.md`
- Mocks: `docs/mocks/pages/factory`

## Depends on

- [005 — Serve the UI and API on loopback](005-local-web-host.md)

## Scope

- Import `docs/design-system/tokens/tokens.css` and component styles into the app build.
- Top bar, brand lockup, page layout and skip link as Angular components.
- Loading and error states of the page frame.

## Out of scope

- Board content (slice 023).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Component tests: theme follows the OS setting; skip link moves focus to main.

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

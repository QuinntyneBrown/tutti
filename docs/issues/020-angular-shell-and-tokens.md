# 020 — Angular shell, tokens and theming

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

The factory page frame from the mocks (top bar, brand lockup, layout grid) renders in Angular with the design system's tokens, in light and dark themes.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (theme follows `prefers-color-scheme`)

## Design

- [Detailed design](../detailed-designs/web-ui/app-shell/README.md)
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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Magic Patterns: the "Tutti App" design's Factory screen (osId jfw7pqSfpTiVt7hto7gYNw, screen nYebts8Y4KGQHa4cuTVSVK) covers the frame, the loading and error states, and the theme toggle; nothing new was needed in Magic Patterns.
- Mocks: every `pages/factory` state now uses the Magic Patterns header (factory name and Wi-Fi, sync pill, settings, theme toggle, New job) and the three-region grid with an Activity region. The factory name is the page `h1`. Intentional difference: region contents (peer cards, four-column board) keep the older layout until 023 and later slices replace them.
- Design system: new App frame page (since folded into [Layout primitives](../design-system/components/layout.html)) and `.app-frame`, `.topbar__context`, `.topbar__actions`, `.sync-pill` and `.factory__*` classes; the Top bar page now allows New job in the bar, as in Magic Patterns.
- Behaviour over look: Magic Patterns defaults to dark, but L2-056 has the theme follow the OS; the toggle overrides it and the choice is kept in localStorage (`tutti-theme`).
- Until factories exist (044), the page title is this computer's name from `GET /api/node` and the sync pill reads "this computer only".

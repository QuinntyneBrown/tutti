# 224 — Explore live plots with legends and a shared cursor

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users compare historical and live series over the same interval.

## Requirements

- [L2-224 — Live plots with legends and shared cursor](../specs/L2.md#l2-224-live-plots-with-legends-and-shared-cursor)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Mock — [Live plots](../mocks/components/plots.html) · Catalog — [Live plots](../design-system/components/plots.html) · [Detailed design](../detailed-designs/web-ui/plots/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [220](220-cupola-time.md)
- Distinct behaviours to review and implement where missing — [plot-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/plot/plot-view.component.ts), [plot-legend](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/plot/plot-legend.component.ts), [stacked-plot-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/plot/stacked-plot/stacked-plot-view.component.ts).

## Acceptance criteria

1. Support single, overlaid and stacked plots with axes, legends, grids, limits, pointer readout, pan, zoom, pause and reset. Synchronize the stacked cursor and time axis.
2. Add and remove a series live. Verify gaps, empty data, resize, keyboard controls and readable alternatives for values and series identity in both themes.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L2-224)
- [x] 2. Journeys updated at start (Stream C, no existing route change)
- [x] 3. Magic Patterns design confirmed (UI) — Tutti App surface, border and Signal palette tokens
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/components/plots.html`
- [x] 5. Design system updated (UI) — `components/plots.html`, `components.css`, `index.html`, `README.md`
- [x] 6. Detailed design written (`docs/detailed-designs/web-ui/plots/README.md` + `diagrams/plots.png`)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`tutti` 305/305, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

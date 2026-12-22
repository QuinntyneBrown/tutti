# 225 — Configure bar, scatter and series displays

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users compare categories and paired measurements and adjust how each series appears.

## Requirements

- [L2-225 — Bar, scatter and plot series configuration](../specs/L2.md#l2-225-bar-scatter-and-plot-series-configuration)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Mock — [Charts](../mocks/components/charts.html) · Catalog — [Charts](../design-system/components/charts.html) · [Detailed design](../detailed-designs/web-ui/charts/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [221](221-cupola-inspectors.md), [224](224-cupola-plots.md), [215](215-cupola-visual-controls.md)
- Distinct behaviours to review and implement where missing — [bar-graph-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/charts/bar/bar-graph-view.component.ts), [scatter-plot-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/charts/scatter/scatter-plot-view.component.ts), [plot-series-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/plot-series/plot-series-inspector-view.component.ts).

## Acceptance criteria

1. Render bar and scatter data with labelled axes. Edit series colours, points, lines, interpolation, grid, limits, legends and axis choices through the inspector.
2. Change the axis assignment, edit a series, then restore the host configuration. Verify the chart and legend agree and missing or invalid samples remain distinguishable.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L2-225)
- [x] 2. Journeys updated at start (Stream C, no existing route change)
- [x] 3. Magic Patterns design confirmed (UI) — Tutti App chart and form tokens
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/components/charts.html`
- [x] 5. Design system updated (UI) — `components/charts.html`, `components.css`, `index.html`, `README.md`
- [x] 6. Detailed design written (`docs/detailed-designs/web-ui/charts/README.md` + `diagrams/charts.png`)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`tutti` 306/306, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

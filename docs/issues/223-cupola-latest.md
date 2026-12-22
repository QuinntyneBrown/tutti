# 223 — Show latest values in tables and flowing columns

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

Let users compare the latest available data across several sources in compact layouts.

## Requirements

- [L2-223 — Latest value tables and autoflow view](../specs/L2.md#l2-223-latest-value-tables-and-autoflow-view)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Mock — [Latest values](../mocks/components/latest-values.html) · Catalog — [Latest values](../design-system/components/latest-values.html) · [Detailed design](../detailed-designs/web-ui/latest-values/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [222](222-cupola-table.md)
- Distinct behaviours to review and implement where missing — [lad-table-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/lad/lad-table-view.component.ts), [lad-table-set-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/lad/lad-table-set-view.component.ts), [autoflow-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/autoflow/autoflow-view.component.ts).

## Acceptance criteria

1. Support single and grouped latest-value tables and a responsive autoflow view. Seed values within the time bounds and update by source without replacing newer samples with older ones.
2. Resize the host, change the time range and remove a source. Check row placement, units, missing values, stale states and cleanup.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L2-223)
- [x] 2. Journeys updated at start (Stream C, no existing route change)
- [x] 3. Magic Patterns design confirmed (UI) — Tutti App Table and surface tokens
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/components/latest-values.html`
- [x] 5. Design system updated (UI) — `components/latest-values.html`, `components.css`, `index.html`, `README.md`
- [x] 6. Detailed design written (`docs/detailed-designs/web-ui/latest-values/README.md` + `diagrams/latest-values.png`)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`tutti` 304/304, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

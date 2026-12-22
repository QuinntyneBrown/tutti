# 227 — Compose conditions, filters and summary widgets

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users define conditions and see how the resulting values and styling change.

## Requirements

- [L2-227 — Conditions, filters and summary widgets](../specs/L2.md#l2-227-conditions-filters-and-summary-widgets)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Conditions detailed design](../detailed-designs/web-ui/conditions/README.md) · [HTML mock](../mocks/components/conditions.html) · [Design system catalog](../design-system/components/conditions.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [221](221-cupola-inspectors.md)
- Distinct behaviours to review and implement where missing — [condition-set-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/conditions/condition-set/condition-set-view.component.ts), [derived-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/conditions/derived/derived-view.component.ts), [filter-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/conditions/filters/filter-inspector-view.component.ts), [summary-widget-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/conditions/summary-widget/summary-widget-view.component.ts), [condition-widget-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/conditions/widget/condition-widget-view.component.ts).

## Acceptance criteria

1. Support condition and criterion editing, triggers and outputs, derived values, filter scope and controls, summaries, test data and condition-driven widgets.
2. Change a criterion and verify the matching widget, summary and filter output. Cover removal, missing inputs and test mode without changing live readings.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [conditions.html](../mocks/components/conditions.html)
- [x] 5. Design system updated (UI) — [conditions.html](../design-system/components/conditions.html)
- [x] 6. Detailed design written — [conditions/README.md](../detailed-designs/web-ui/conditions/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`conditions.spec.ts`, `tutti` 308/308, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

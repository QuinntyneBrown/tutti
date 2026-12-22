# 226 — Add configurable dial and meter gauges

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

Let users compare the latest numeric reading to its configured bounds and limits.

## Requirements

- [L2-226 — Configurable dial and meter gauges](../specs/L2.md#l2-226-configurable-dial-and-meter-gauges)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Gauges detailed design](../detailed-designs/web-ui/gauges/README.md) · [HTML mock](../mocks/components/gauges.html) · [Design system catalog](../design-system/components/gauges.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [220](220-cupola-time.md), [221](221-cupola-inspectors.md)
- Distinct behaviours to review and implement where missing — [gauge-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/gauge/gauge-view.component.ts), [gauge-options-inspector](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/gauge/gauge-options-inspector.component.ts).

## Acceptance criteria

1. Implement filled and needle dials and vertical and inverted instruments. Use the existing Meter unchanged for horizontal percentage display. Document omitted horizontal scale and threshold options. Expose form, bound mode and numeric options.
2. Check changed bounds, zero, out-of-range, invalid and stale samples. Show the value, units and state in text as well as colour.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [gauges.html](../mocks/components/gauges.html)
- [x] 5. Design system updated (UI) — [gauges.html](../design-system/components/gauges.html)
- [x] 6. Detailed design written — [gauges/README.md](../detailed-designs/web-ui/gauges/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`gauges.spec.ts`, `tutti` 307/307, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

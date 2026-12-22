# 231 — Coordinate event tracks on a shared timeline

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users compare time-based views and select an event on a common axis.

## Requirements

- [L2-231 — Coordinated timeline and event tracks](../specs/L2.md#l2-231-coordinated-timeline-and-event-tracks)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Timeline detailed design](../detailed-designs/web-ui/timeline/README.md) · [HTML mock](../mocks/components/timeline.html) · [Design system catalog](../design-system/components/timeline.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [220](220-cupola-time.md), [218](218-cupola-browse.md)
- Distinct behaviours to review and implement where missing — [time-axis](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/time-strip/time-axis.component.ts), [time-strip-row](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/time-strip/time-strip-row.component.ts), [time-strip-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/time-strip/time-strip-view.component.ts), [event-track-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/events/event-track-view.component.ts).

## Acceptance criteria

1. Render aligned ticks, row labels, child views and event markers. Support global and independent bounds, fixed and real-time modes and restricted interactions.
2. Resize rows, switch mode and select an event. Verify alignment, selection feedback and that changing an independent range leaves the global range unchanged.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [timeline.html](../mocks/components/timeline.html)
- [x] 5. Design system updated (UI) — [timeline.html](../design-system/components/timeline.html)
- [x] 6. Detailed design written — [timeline/README.md](../detailed-designs/web-ui/timeline/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`timeline.spec.ts`, `tutti` 311/311, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

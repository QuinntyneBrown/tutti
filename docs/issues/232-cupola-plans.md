# 232 — Review activities in plans, Gantt charts and time lists

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users locate an activity in multiple views and inspect its progress and state.

## Requirements

- [L2-232 — Plans, Gantt charts, time lists and activity inspectors](../specs/L2.md#l2-232-plans-gantt-charts-time-lists-and-activity-inspectors)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Plans detailed design](../detailed-designs/web-ui/plans/README.md) · [HTML mock](../mocks/components/plans.html) · [Design system catalog](../design-system/components/plans.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [231](231-cupola-timeline.md), [221](221-cupola-inspectors.md)
- Distinct behaviours to review and implement where missing — [plan-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/plan/plan-view.component.ts), [gantt-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/gantt/gantt-view.component.ts), [time-list-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/time-list/time-list-view.component.ts), [activity-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/inspector/activity-inspector-view.component.ts), [plan-monitoring-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/plans/inspector/plan-monitoring-view.component.ts).

## Acceptance criteria

1. Render plans, Gantt bars and sortable, filterable time lists with temporal states, durations and progress. Connect selection to the activity and monitoring inspectors.
2. Change status and duration through the host and compare all views. Verify read-only mode, boundary times, a filtered-out selection and a rejected update.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [plans.html](../mocks/components/plans.html)
- [x] 5. Design system updated (UI) — [plans.html](../design-system/components/plans.html)
- [x] 6. Detailed design written — [plans/README.md](../detailed-designs/web-ui/plans/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`plans.spec.ts`, `tutti` 312/312, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

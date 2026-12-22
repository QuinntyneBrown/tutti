# 222 — Inspect streaming rows and configure table columns

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users inspect changing values, isolate records and manage their table layout.

## Requirements

- [L2-222 — Streaming telemetry table](../specs/L2.md#l2-222-streaming-telemetry-table)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Mock — [StreamingTable](../mocks/components/streaming-table.html) · Catalog — [StreamingTable](../design-system/components/streaming-table.html) · [Detailed design](../detailed-designs/web-ui/streaming-table/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [220](220-cupola-time.md)
- Distinct behaviours to review and implement where missing — [table-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/table/table-view.component.ts).
- Existing equivalents or compositions to **skip** — [column-menu](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/table/column-menu.component.ts), [datum-detail-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/datum-detail/datum-detail-view.component.ts). See the epic for differences.

## Acceptance criteria

1. Build a streaming view around the unchanged Table with historical and live rows, sorting, filtering, marking, pause and resume, column visibility and order, and the source table actions. Compose Menu and DescriptionList for commands and datum details.
2. Demonstrate a stream changing while paused. Check that the current filter, column choices, marks and focus survive updates. Cover limit, stale and missing values with readable labels.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L2-222)
- [x] 2. Journeys updated at start (Stream C, no existing route change)
- [x] 3. Magic Patterns design confirmed (UI) — Tutti App Table, Menu and DescriptionList treatments
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/components/streaming-table.html`
- [x] 5. Design system updated (UI) — `components/streaming-table.html`, `components.css`, `index.html`, `README.md`
- [x] 6. Detailed design written (`docs/detailed-designs/web-ui/streaming-table/README.md` + `diagrams/streaming-table.png`)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`tutti` 303/303, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

# 228 — Arrange embedded views on a dashboard canvas

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users select, position and resize dashboard items and review a draft before saving it.

## Requirements

- [L2-228 — Dashboard canvas](../specs/L2.md#l2-228-dashboard-canvas)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Magic Patterns · Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=gKAehaLMfHJvURN8gCb4km)
- [Mocks](../mocks/pages/dashboard-canvas/default.html) · [Catalog and API](../design-system/components/dashboard-canvas.html) · [Detailed design](../detailed-designs/web-ui/dashboard-canvas/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [218](218-cupola-browse.md)
- Distinct behaviours to review and implement where missing — [display-layout-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/display-layout/display-layout-view.component.ts), [layout-frame](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/display-layout/layout-frame.component.ts), [embedded-object-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/embedded/embedded-object-view.component.ts).

## Acceptance criteria

1. Render a frame and its configured embedded view. Support selection, move, resize, layout geometry, styling, commit and cancel with host-owned layout data.
2. Exercise pointer and keyboard edits, canvas bounds, unavailable embedded content, cancellation and reloading a saved configuration. Release removed views.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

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

Stream C adds no route. The mocks use the standard Tutti shell around the design sample. The [consumer fixture](../../frontend/projects/components/src/lib/dashboard-canvas/dashboard-canvas.spec.ts) failed first on missing exports, then on pointer edits and rapid key repeats. The built library passed Chromium keyboard, pointer, focus, reduced motion and axe checks at 320 and 2560 px in both themes.

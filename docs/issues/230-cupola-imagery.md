# 230 — Explore image history with annotations and orientation

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users navigate time-stamped images and see exactly which region an annotation describes.

## Requirements

- [L2-230 — Image history with annotations and orientation](../specs/L2.md#l2-230-image-history-with-annotations-and-orientation)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Imagery detailed design](../detailed-designs/web-ui/imagery/README.md) · [HTML mock](../mocks/components/imagery.html) · [Design system catalog](../design-system/components/imagery.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [220](220-cupola-time.md), [221](221-cupola-inspectors.md), [215](215-cupola-visual-controls.md)
- Distinct behaviours to review and implement where missing — [imagery-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/imagery/imagery-view.component.ts), [imagery-time-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/imagery/time-strip/imagery-time-view.component.ts), [annotations-layer](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/imagery/annotations/annotations-layer.component.ts), [compass](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/imagery/compass/compass.component.ts).

## Acceptance criteria

1. Provide thumbnail history, time-based selection, zoom, pan, reset, viewport indication, brightness, contrast, orientation and a selectable annotation layer with region selection.
2. Check overlays stay aligned through zoom, pan and resize. Verify keyboard navigation, restricted interaction, missing imagery and out-of-order loads.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [imagery.html](../mocks/components/imagery.html)
- [x] 5. Design system updated (UI) — [imagery.html](../design-system/components/imagery.html)
- [x] 6. Detailed design written — [imagery/README.md](../detailed-designs/web-ui/imagery/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`imagery.spec.ts`, `tutti` 310/310, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

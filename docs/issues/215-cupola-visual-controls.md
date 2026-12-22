# 215 — Add range sliders and palette swatches to the Tutti design system and library

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

Let users adjust an image filter or choose a chart colour without relying on colour alone.

## Requirements

- [L2-215 — Range sliders and palette swatches](../specs/L2.md#l2-215-range-sliders-and-palette-swatches)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Mocks — [RangeSlider](../mocks/components/range-slider.html) · [SwatchPicker](../mocks/components/swatch-picker.html)
- Catalog — [RangeSlider](../design-system/components/range-slider.html) · [SwatchPicker](../design-system/components/swatch-picker.html)
- [Interaction design](../detailed-designs/web-ui/design-system-and-shell/README.md#range-sliders-and-palette-swatches)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [081](081-frontend-angular-workspace.md) and [083](083-align-with-magic-patterns.md), both completed.
- Existing equivalents or compositions to **skip** — [menu](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/menus/menu.component.ts), [super-menu](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/menus/super-menu.component.ts), [tooltip](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/tooltips/tooltip.component.ts). See the epic for differences.
- [Cupola form control designs](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/components/form-controls.html)
- [Cupola button and toggle states](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/components/buttons.html)

## Acceptance criteria

1. Cover the slider and constrained swatch picker from Cupola’s form-controls page. Show keyboard steps, min/max, current value and reset for sliders. Expose selected swatch names and a visible focus indicator.
2. Keep existing menu, icon button, tooltip, radio and grouped-choice behaviour. Record the differences for Cupola’s menu, super-menu and tooltip in the epic without implementing their extra options.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L2-215)
- [x] 2. Journeys updated at start (Stream C, no existing route change)
- [x] 3. Magic Patterns design confirmed (UI) — Tutti App form tokens and focus/surface rules
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/components/range-slider.html`, `swatch-picker.html`
- [x] 5. Design system updated (UI) — `components/range-slider.html`, `components/swatch-picker.html`, `components.css`, `index.html`, `README.md`
- [x] 6. Detailed design written (`design-system-and-shell/README.md#range-sliders-and-palette-swatches` + `diagrams/visual-controls.png`)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`tutti` 302/302, `components` 403/403, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

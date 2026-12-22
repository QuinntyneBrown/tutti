# 213 — Add numeric entry alongside existing Tutti form controls

**Status:** Open · **Type:** Slice · **Journey:** n/a · **Effort:** 1 day

## Goal

Let people enter a numeric value or clear it without confusing an empty field with zero.

## Requirements

- To be added (L2-NNN) — define the missing library behaviour during implementation.
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Detailed design for the additions is to be written during implementation.

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [081](081-frontend-angular-workspace.md) and [083](083-align-with-magic-patterns.md), both completed.
- Distinct behaviours to review and implement where missing — [number-field](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/number-field/number-field.component.ts).
- Existing equivalents or compositions to **skip** — [form](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/form.component.ts), [text-field](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/text-field/text-field.component.ts), [text-area](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/text-area/text-area.component.ts), [checkbox](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/checkbox/checkbox.component.ts), [select-field](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/select-field/select-field.component.ts), [toggle-switch](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/toggle-switch/toggle-switch.component.ts). See the epic for differences.
- [Cupola form control designs](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/components/form-controls.html)

## Acceptance criteria

1. Use the existing Form and FormField contracts. Add only the missing numeric control. Demonstrate a labelled value, zero, negative values, invalid input and clearing to null.
2. Use the existing text, textarea, selection, toggle and checkbox controls as supplied. Document the differences in the epic. Do not add a second form renderer, a Cupola provider layer or new options on existing fields.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

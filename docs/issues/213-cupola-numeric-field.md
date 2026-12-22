# 213 — Add numeric entry alongside existing Tutti form controls

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 1 day

## Goal

Let people enter a numeric value or clear it without confusing an empty field with zero.

## Requirements

- [L2-213 — Numeric form entry](../specs/L2.md#l2-213-numeric-form-entry)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Numeric entry design and sequence](../detailed-designs/web-ui/design-system-and-shell/README.md#numeric-entry)
- [Magic Patterns Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) uses Field and inputClass in NewJobDialog. Reuse its mono input and error treatment with native numeric editing. No new screen.
- [Responsive mock](../mocks/components/number-field.html) and [catalog and API](../design-system/components/number-field.html)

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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Stream C, one day. No existing journey changes. The [consumer test](../../frontend/projects/tutti/src/app/number-field.spec.ts) first failed with TS2305 for the missing export. Chromium checks of the built Angular fixture, mock and catalog covered label clicks, keyboard focus and partial and signed input at 320 and 2560 px in light and dark with reduced motion. The host supplies domain errors such as a negative retry interval.

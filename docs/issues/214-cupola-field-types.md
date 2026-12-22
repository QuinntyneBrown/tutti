# 214 — Add suggestions, local date and time, files and destination selection

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let people enter a suggested value, choose a date and time, select a local file or pick a destination in a tree.

## Requirements

- [L2-214 — Local field choices](../specs/L2.md#l2-214-local-field-choices)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Detailed design for the additions is to be written during implementation.

- [Factory fields](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) and [Object tree](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=u7KCU2HthPnEhGU1o7n3DB) supply existing field and row treatments. Native chooser popups follow browser appearance. No application screen changed.
- Mocks — [SuggestionField](../mocks/components/suggestion-field.html) · [LocalDateTime](../mocks/components/local-date-time.html) · [FileField](../mocks/components/file-field.html) · [DestinationPicker](../mocks/components/destination-picker.html)
- Catalog — [SuggestionField](../design-system/components/suggestion-field.html) · [LocalDateTime](../design-system/components/local-date-time.html) · [FileField](../design-system/components/file-field.html) · [DestinationPicker](../design-system/components/destination-picker.html)
- [Interaction design](../detailed-designs/web-ui/design-system-and-shell/README.md#local-field-choices)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [213](213-cupola-numeric-field.md), [216](216-cupola-tree.md)
- Distinct behaviours to review and implement where missing — [autocomplete](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/autocomplete/autocomplete.component.ts), [datetime](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/datetime/datetime.component.ts), [file-input](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/file-input/file-input.component.ts).
- Existing equivalents or compositions to **skip** — [composite](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/composite/composite.component.ts), [locator](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/forms/controls/locator/locator.component.ts). See the epic for differences.
- [Cupola form control designs](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/components/form-controls.html)

## Acceptance criteria

1. Distinguish editable suggestions from JobPicker’s multi-job selection, and a combined date-time value from separate TextField date and time modes. Exercise free text, a suggestion, cancellation and a cleared date.
2. Show the selected filename or no selection without uploading data. Use the tree for the design’s destination picker with disabled parents and reasons. Reuse TextField for the simpler locator and FormRow for grouped fields.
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

Stream C, 3 days. No journey changes. The [public consumer test](../../frontend/projects/tutti/src/app/local-fields.spec.ts) failed on missing exports before implementation and passed afterward. Chromium covered both themes at 320 and 2560 px with reduced motion, fixture keyboard and pointer interaction, and mock and catalog widths.

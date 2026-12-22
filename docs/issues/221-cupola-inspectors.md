# 221 — Inspect and annotate selected items in Tutti panels

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users inspect properties, elements, numeric and image data, annotations and conditional styling for a selection.

## Requirements

- [L2-221 — Selection inspector](../specs/L2.md#l2-221-selection-inspector)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Magic Patterns · Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nGedjJfBngnVtktnDQihUc) · [Mocks](../mocks/pages/inspector/default.html) · [Catalog and API](../design-system/components/inspector.html) · [Detailed design](../detailed-designs/web-ui/selection-inspector/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [214](214-cupola-field-types.md), [217](217-cupola-shell.md)
- Distinct behaviours to review and implement where missing — [annotations-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/annotations/annotations-inspector-view.component.ts), [data-visualization-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/data-visualization/data-visualization-inspector-view.component.ts), [imagery-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/data-visualization/imagery-inspector-view.component.ts), [numeric-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/data-visualization/numeric-inspector-view.component.ts), [styles-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/styles/styles-inspector-view.component.ts).
- Existing equivalents or compositions to **skip** — [elements-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/elements/elements-inspector-view.component.ts), [properties-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/inspector/properties/properties-inspector-view.component.ts). See the epic for differences.

## Acceptance criteria

1. Render the correct panel for the selection. Use existing List, Fact and DescriptionList for element and property rows. Support formatted values, annotation creation, tags, conditional style bindings, enabling and cycling styles.
2. Exercise an empty selection, switching between types, changes from the host and rejected edits. Ensure writes target the selected item and no old selection leaks through.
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

Stream C only. No route changes. The mocks use the shared Studio header and mock navigation for the six design states. [Consumer tests](../../frontend/projects/components/src/lib/selection-inspector/selection-inspector.spec.ts) failed first on the missing export. Chromium checked the built package at 320 and 2560 px in both themes with reduced motion, focus, keyboard tag entry, pointer actions and no serious or critical axe findings.

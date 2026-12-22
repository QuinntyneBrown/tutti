# 218 — Browse folders and preview selected objects

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users switch presentations, preview an item and return to the same folder and selection.

## Requirements

- [L2-218 — Folder browsing and object previews](../specs/L2.md#l2-218-folder-browsing-and-object-previews)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Magic Patterns · Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=xcVrjPPGFALFrqiogNz3dF)
- [Seven mock states](../mocks/pages/object-browser/default.html) · [Catalog and API](../design-system/components/object-browser.html) · [Detailed design](../detailed-designs/web-ui/object-browser/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [216](216-cupola-tree.md)
- Distinct behaviours to review and implement where missing — [browse](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/browse/browse.component.ts), [view-host](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/browse/view-host.component.ts).
- Existing equivalents or compositions to **skip** — [preview](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/actions/view-large/preview.component.ts), [folder-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/folder/folder-view.component.ts), [folder-list-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/folder/folder-list-view.component.ts), [folder-view-toggle](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/folder/folder-view-toggle.component.ts), [generic-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/views/generic/generic-view.component.ts). See the epic for differences.

## Acceptance criteria

1. Host selectable object views using a typed view contract. Compose cards, list items, ButtonGroup, Dialog and DescriptionList for folder layouts, switching, preview and fallback. Keep navigation and view choice in the host.
2. Change paths while loading, change presentation and close the preview. Check empty folders, unknown view types and disposal of the old view.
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

Stream C adds a reusable composition without a new route. The mocks use the standard Tutti shell and show the preview in Dialog over the folder instead of the inline state sample on the design sheet. The [public acceptance fixture](../../frontend/projects/components/src/lib/object-browser/object-browser.spec.ts) failed first on the three missing exports. Chromium checked the built library at 320 and 2560 px in both themes with reduced motion, keyboard, pointer, focus return and axe.

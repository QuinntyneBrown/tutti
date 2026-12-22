# 216 — Navigate an object tree and resize its pane

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users expand a hierarchy, act on a specific path and adjust the navigation pane.

## Requirements

- [L2-216 — Object tree navigation](../specs/L2.md#l2-216-object-tree-navigation)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Tutti App · Object tree and splitter](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=u7KCU2HthPnEhGU1o7n3DB)
- [Six mock states](../mocks/pages/object-tree/default.html) · [Catalog and API](../design-system/components/object-tree.html) · [Detailed design](../detailed-designs/web-ui/object-tree/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [081](081-frontend-angular-workspace.md) and [083](083-align-with-magic-patterns.md), both completed.
- Distinct behaviours to review and implement where missing — [tree](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/tree/tree.component.ts), [tree-node](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/tree/tree-node.component.ts), [splitter](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib/splitter/splitter.component.ts), [tree-pane](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/tree-pane/tree-pane.component.ts).

## Acceptance criteria

1. Resolve children through the host. Preserve the selected path when an item appears in two branches. Expose activation, contextual actions and the selectable directive.
2. Exercise loading, empty branches and failure, pointer drag and keyboard resize, pane bounds, focus and expansion after a refresh.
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

Stream C only. No route or journey changes. The [public fixture](../../frontend/projects/components/src/lib/object-tree/object-tree.spec.ts) failed first on missing exports. Chromium exercised the compiled fixture in dark and light at 320 and 2560 px with reduced motion, keyboard selection, captured drag and axe checks. The mock bar switches between the design’s examples. The consuming host owns contextual commands and multi-selection.

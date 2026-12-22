# 217 — Compose a resizable Tutti workspace and status strip

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users adjust navigation and inspector widths and see ordered status information alongside their work.

## Requirements

- [L2-217 — Split workspace and status strip](../specs/L2.md#l2-217-split-workspace-and-status-strip)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Magic Patterns · Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=inrwktng5dXzmVfYAJq96m) · [Mocks](../mocks/pages/workspace/default.html) · [Catalog and API](../design-system/components/workspace.html) · [Detailed design](../detailed-designs/web-ui/split-workspace/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [216](216-cupola-tree.md)
- Distinct behaviours to review and implement where missing — [app-shell](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/app-shell/app-shell.component.ts), [status-bar](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/status-bar/status-bar.component.ts).
- Existing equivalents or compositions to **skip** — [app](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/app.ts), [app-bar](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/app-bar/app-bar.component.ts), [app-logo](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/app-logo/app-logo.component.ts), [about-dialog](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/about-dialog/about-dialog.component.ts), [licenses](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/licenses/licenses.component.ts), [toolbar-container](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/toolbar/toolbar-container.component.ts), [inspector-pane](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/inspector-pane/inspector-pane.component.ts). See the epic for differences.

## Acceptance criteria

1. Add only the split workspace and ordered indicator strip. Compose existing AppFrame, TopBar, Lockup, Toolbar, Panel, Tabs and Dialog as supplied. Provide new projected regions for the distinct workspace layout.
2. Exercise pane resizing, narrow layouts and host-supplied status entries. Show About and licence content as examples in existing surfaces. Keep all existing shell behaviour, branding and routes.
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

Stream C only. No routes or existing controls changed. The [host fixture](../../frontend/projects/components/src/lib/split-workspace/workspace-fixture.html) uses TopBar’s Lockup and puts About and licences in Dialog. The mock bar selects each static state from the design. [Acceptance tests](../../frontend/projects/components/src/lib/split-workspace/split-workspace.spec.ts) failed first on missing exports. Chromium checked the compiled fixture at 320 and 2560 px in both themes with reduced motion, arrow keys, dragging, overflow checks and no serious or critical axe findings.

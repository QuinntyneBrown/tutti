# 229 — Compose flexible panes, tabs and safe linked views

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users organize views into resizable groups and tabs and configure links and embedded pages.

## Requirements

- [L2-229 — Flexible panes, hosted tabs and safe linked views](../specs/L2.md#l2-229-flexible-panes-hosted-tabs-and-safe-linked-views)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Flexible layouts detailed design](../detailed-designs/web-ui/flexible-layouts/README.md) · [HTML mock](../mocks/components/flexible-layouts.html) · [Design system catalog](../design-system/components/flexible-layouts.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [228](228-cupola-canvas.md), [221](221-cupola-inspectors.md)
- Distinct behaviours to review and implement where missing — [flexible-layout-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/flexible-layout/flexible-layout-view.component.ts), [web-page-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/web-page/web-page-view.component.ts), [link-options-inspector-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/inspector/link-options-inspector-view.component.ts).
- Existing equivalents or compositions to **skip** — [tabs-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/tabs/tabs-view.component.ts), [hyperlink-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/layouts/hyperlink/hyperlink-view.component.ts). See the epic for differences.

## Acceptance criteria

1. Support frame selection, splitter resizing, container removal, saved styles, hosted tab content and the link inspector. Use existing Tabs, Link and Button unchanged. Emit updated configuration for the host.
2. Test persisted layout edits, sandboxed frame display under Tutti policy and rejection of unsafe or blank URLs. Keep the workspace usable if an embed fails.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [flexible-layouts.html](../mocks/components/flexible-layouts.html)
- [x] 5. Design system updated (UI) — [flexible-layouts.html](../design-system/components/flexible-layouts.html)
- [x] 6. Detailed design written — [flexible-layouts/README.md](../detailed-designs/web-ui/flexible-layouts/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`flexible-layouts.spec.ts`, `tutti` 309/309, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.

# 290 — Drag the dividers between the factory page panels

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 1 day

## Goal

On the factory page the owner drags the line between Jobs and Activity, and the line between Computers and the right side, like pane dividers in VS Code, and finds the sizes kept after a reload.

## Requirements

- [L2-268](../specs/L2.md#l2-268-resizable-factory-page-panels) — Resizable factory page panels

## Design

- [Detailed design](../detailed-designs/web-ui/factory-panes/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L1-018 and new L2-268
- [x] 2. Journeys updated at start — J09
- [x] 3. Magic Patterns design confirmed (UI) — file "Tutti Peer Network Branding", design "Tutti App": added draggable dividers to the [Factory screen](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK)
- [x] 4. HTML mocks match the design (UI) — dividers on the factory mocks, with new `resizing` and `resized` states
- [x] 5. Design system updated (UI) — layout primitives and the line splitter in `components.css`
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The existing `Splitter` was extended with `orientation`, `variant` and a `restore` output. `SplitWorkspace` uses the defaults and is unchanged, except that a press on its handle no longer starts a text selection.
- Minimum sizes: Computers 360px, the right column 560px, Jobs 280px (or its default height in a short window) and Activity 96px.
- The browser remembers the Computers width and the Activity height, so Jobs takes up any change in window size. A smaller window clamps what is shown and keeps the stored values.
- `npm test` runs a fixed selection of cases (L2-253), so these tests sit outside it: `layout.resize.spec.ts`, `splitter.spec.ts`, `factory-panes.spec.ts` (Angular and Playwright). They run with `npm test` and `npm run e2e` in `frontend/`.

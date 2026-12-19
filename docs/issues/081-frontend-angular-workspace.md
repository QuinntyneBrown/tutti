# 081 — Frontend Angular workspace with an app and a component library

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 0.5 days

## Goal

The UI code lives in an Angular workspace at `frontend/`, off the repository root, with two projects: the `tutti-web` application the node serves, and a `components` library for shared UI components that the application imports as `@tutti/components`.

## Requirements

- [L2-042](../specs/L2.md#l2-042-local-web-host) — Local web host (unchanged: the app build still lands in `backend/src/Tutti.Node/wwwroot`)

## Design

- [Solution layout](../detailed-designs/node-host/solution-layout/README.md)
- [Local web host](../detailed-designs/node-host/local-web-host/README.md)
- [ADR-0001](../adr/general/0001-node-stack-and-repository-layout.md), amended for the new layout

## Depends on

- [004 — Scaffold the node solution and test harness](004-scaffold-node-solution.md)

## Scope

- Move `src/Tutti.Web` to `frontend/` with `git mv`, so history is kept; the app's sources move to `frontend/projects/tutti-web`.
- Generate the `components` library (`frontend/projects/components`, selector prefix `tutti`, package `@tutti/components`).
- Map `@tutti/components` to the library's source in `frontend/tsconfig.json`, so the app needs no separate library build.
- `npm test` in `frontend` tests both projects; `npm run build` builds the app; `npm run build:components` packages the library.
- Point `scripts/test.mjs`, the README, `.gitignore`, the node's missing-UI warning and the designs at `frontend/`.

## Out of scope

- Real components in the library and moving app UI into it: later UI slices add them.
- Renaming the `Tutti.Web` container in the design diagrams: it names the UI container, not a folder.

## Acceptance tests

- `component-library.spec.ts` in the app imports `Components` from `@tutti/components` and renders it.
- The existing app tests and the library's generated test pass under `npm test`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — N/A: no behaviour changes; L2-042 still holds.
- [x] 2. Journeys updated at start — N/A: repository layout only, no journey changes.
- [x] 3. Magic Patterns design confirmed (UI) — N/A: nothing visible changes.
- [x] 4. HTML mocks match the design (UI) — N/A: nothing visible changes.
- [x] 5. Design system updated (UI) — N/A: nothing visible changes.
- [x] 6. Detailed design written — solution layout and local web host designs updated.
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to the `major-fixes` branch

## Notes

- Run `npm ci --prefix frontend` once after pulling this change; the old `src/Tutti.Web/node_modules` can be deleted.
- This work is on the long-lived `major-fixes` branch, not `main`, at the user's request.

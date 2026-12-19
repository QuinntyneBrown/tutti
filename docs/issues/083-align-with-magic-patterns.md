# 083 — Align specs, mocks, design system and UI code with the Magic Patterns design

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

## Goal

The Magic Patterns file **Tutti Peer Network Branding** is the single source of look and layout. The UI requirements, the HTML mocks, the design system, the Angular `components` library and the Issues Viewer all follow it. The specs still decide behaviour: the agent-job model (kinds, statuses, computers, slots, consent) is kept, and the Magic Patterns Factory and Welcome screens were rebuilt on that model.

## Requirements

- [L2-035](../specs/L2.md#l2-035-factory-onboarding-page) — Factory onboarding page (Welcome cards, factories on this network; AC4 added)
- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list (replaces the column board; AC5-AC6 added)
- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer
- [L2-039](../specs/L2.md#l2-039-computers-panel) — Computers panel (network ring and table; AC4 added)
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer
- [L2-055](../specs/L2.md#l2-055-responsive-layouts) — Responsive layouts (rewritten for the panel layout)
- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (dark default, theme toggle; AC6 added)

## Design

- Magic Patterns: design **Tutti App** with the **Factory** and **Welcome** screens, and design **Tutti Logo**.
- [Design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Issues Viewer](../detailed-designs/developer-tooling/issues-viewer/README.md)

## Scope

- Magic Patterns: the Factory screen is rebuilt on the spec model (job kinds, Blocked/Queued/Running/Done, computers, slots). The missing states are added: the New job, job detail, settings, cancel, leave and accept dialogs and drawers, toasts, mesh banners, and the Welcome screen with its Create and Join dialogs. Light theme Stone is set to `#6f6a62` for AA.
- Specs and journeys: the UI requirements are updated to the one-page layout, with the Computers panel, Jobs panel, Activity feed, drawers and the theme toggle.
- Design system: `tokens.css` and `tokens.json` take the Magic Patterns theme (dark default, Night and Paper surfaces, Signal and Signal strong, ok and warn, Inter and JetBrains Mono, 150-220 ms ease-out). Components are restyled, and the new components added (network ring, status track, meter, slots, latency, activity feed). Contrast is checked in both themes.
- Mocks: every page, dialog and notification matches the Magic Patterns screens and states.
- Frontend: the workspace uses SCSS. Each component is in its own folder (`.ts`, `.html`, `.scss`), BEM classes on tokens. The `components` library holds the brand mark and lockup, buttons and the theme toggle, and the app shell header uses it.
- Issues Viewer: restyled with the same tokens and BEM classes.
- AGENTS.md: the frontend conventions are noted.

## Definition of done

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start (J09, J13 wording)
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `major-fixes` (long-lived branch, by request)

## Notes

- Magic Patterns accessibility deviations: light Stone `#7d776e` (4.1:1) becomes `#6f6a62`. Dark subtle text `#827c73` (4.43:1 on surface) becomes `#8a847a`. The primary button hover stays darker (`#b3301a`), not brighter, because white on `#e8432a` is 3.98:1.
- The Magic Patterns preview harness failed on any frame that imported `shared/tutti/data.ts`. The cause was a `let` counter declared after the module-level code that used it (a temporal dead zone at load). It is now declared first.
- L2-055 AC1 now follows Magic Patterns: on phones a job row keeps its status track on a second line.
- The tokens are generated into the library: `frontend/scripts/sync-tokens.mjs` copies `docs/design-system/tokens/tokens.css` to `projects/components/src/styles/_tokens.scss`. `npm test` fails if they drift, and `npm run sync:tokens` fixes it.
- Mocks and design-system pages load Inter and JetBrains Mono from Google Fonts, as Magic Patterns does. The node bundles the fonts itself (`@fontsource`), because its CSP allows only `'self'`.

# 283 — Filter jobs by failure and computer, and remove Troubleshoot from Computers

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

## Goal

On `/jobs`, owners can jump straight to failed jobs with a **Failed** status tab, filter the job list by **Computer**, and see a clean **Computers** panel without the unstyled Troubleshoot link at the bottom.

## Requirements

- [L2-262](../specs/L2.md#l2-262-failed-tab-computer-filter-and-clean-computers-panel) — Failed tab, computer filter and clean Computers panel
- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list
- [L2-109](../specs/L2.md#l2-109-guide-owners-through-verified-repairs) — Guide owners through verified repairs

## Design

- [Magic Patterns · Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) (reuses the confirmed Factory screen's status tabs, filter selects and Computers panel layout in Tutti App)
- [Factory mocks](../mocks/pages/factory/default.html), [Failed tab mock](../mocks/pages/factory/failed.html), [Computer filter no-results mock](../mocks/pages/factory/computer-no-results.html)
- [Status tabs](../design-system/components/status-tabs.html) and [Job filters](../design-system/components/toolbar.html)
- [Detailed design — Job board](../detailed-designs/web-ui/job-board/README.md)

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

Owner request:
- On `https://tutti.local/jobs`, right side filters (`All`, `Blocked`, `Queued`, `Running`, `Done`): add `Failed` so failed jobs are directly viewable.
- Add a filter by machine (labelled **Computer**, matching Tutti's UI vocabulary) in the Jobs filter bar.
- On the left (`Computers` panel), remove the unstyled `Troubleshoot` link (`/diagnostics`). `/diagnostics` stays reachable directly, from job detail, and from workflow readiness checks.

Verification:
- **Mocks & design system:** Updated all 11 Factory mock states and added `pages/factory/failed.html` and `pages/factory/computer-no-results.html`; updated `status-tabs.html`, `toolbar.html`, `assets/components.css` and `README.md`. `check_mocks.py` (35 screens, 348 mocks, 0 errors, 0 warnings), `check_design_system.py` (126 pages, 0 errors, 0 warnings), `check_contrast.py` (158 passed, 0 failed); inspected 20 mock & design-system views and live built Angular screenshots at 360/1280 px in dark & light themes with 0 px horizontal overflow.
- **Detailed design:** Updated `docs/detailed-designs/web-ui/job-board/README.md`, `c4-component.puml`, `class.puml`, added `failed-and-computer.puml` (8 diagrams rendered via PlantUML, 0 failed), and aligned `observability/owner-checks` and `observability/factory-recovery`.
- **ATDD & tests:** Initial Angular and Playwright acceptance tests failed before implementation on missing `Failed` tab, missing `Computer` filter/`selectNode`, and the presence of `a[href="/diagnostics"]` inside `app-computers-panel`. After implementation: `FailedAndNodeQueryTests` (1/1), `job-board-filters.spec.ts` Angular (4/4), full Angular suite (`tutti` 39 files + `components` 104 files / 404 tests), full Playwright suite (229/229 including 6 new cases in `e2e/job-board-filters.spec.ts` with axe WCAG 2.2 AA & 320/1280 px dark/light checks), production build + bundle check (`150.6 KB` initial compressed), and root `npm test` (`371` of `1856` baseline cases).

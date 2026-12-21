# 180 — Keep long job results and prompts within the page

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 0.5 days

## Goal

Read long JSON results and open the job prompt without scrolling the page sideways. Keep the artifact download controls and output within reach at every supported width.

## Requirements

- [L2-055](../specs/L2.md#l2-055-responsive-layouts) — Responsive layouts
- [L2-097](../specs/L2.md#l2-097-download-artifacts-from-a-job-or-workflow-run) — Accessible download controls

## Design

- [Job Detail in Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V)
- [Job with artifacts](../mocks/pages/job/artifacts.html)
- [Responsive layouts](../detailed-designs/web-ui/responsive/README.md)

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

The deployed page for a completed job with a long JSON result measured 1,098 px wide on a 320 px phone. The result value measured 946 px inside a 152 px cell. The prompt also contained a long unbroken string. The artifact list itself fit in 288 px.

Confirmed wrapping in the existing Magic Patterns Job Detail state on desktop and mobile. The updated mock and design system examples fit at 320, 375, 768, 992, 1280 and 2560 px in light and dark. All 184 mocks, 96 design system pages and 156 contrast checks passed.

The new acceptance tests first measured a 4,951 px page at 320 px with long unbroken fixture data. Both now verify the complete result, branch and expanded prompt and a reachable download at all six widths. With integration enabled, `npm test` passed 104 tooling tests, 712 .NET tests, 657 Angular tests and 157 browser tests. Fourteen Windows-specific tooling tests were skipped on macOS.

# 024 — Done-column paging and board virtualization

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

The board stays fast with 1,000 jobs: Done shows the 50 newest with **Show more**, long columns are virtualized, and the bundle stays under budget.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list (AC3)
- [L2-052](../specs/L2.md#l2-052-web-ui-performance) — Web UI performance (AC1-AC2)

## Design

- [Detailed design](../detailed-designs/web-ui/job-board/README.md)
- Mocks: `docs/mocks/pages/factory`

## Depends on

- [023 — Job board](023-job-board.md)

## Scope

- **Show more** with cursor paging.
- CDK virtual scroll for columns.
- Angular build budget of 300 KB compressed initial bundle; lazy-loaded drawers and dialogs.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-036 AC3.
- L2-052 AC1 (build fails above budget); AC2 measured with a Playwright trace script.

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

- Angular budgets measure raw size, so the 300 KB compressed budget is checked by `scripts/check-bundle.mjs` after `ng build`, tested in `tests/bundle-budget.test.mjs`.
- Measuring found a bug: active jobs were capped at one 200-job page. `JobsStore` now follows the cursor for active jobs.
- Perf run: `python scripts/perf-board.py http://localhost:5392 "C:/Program Files/Google/Chrome/Application/chrome.exe" --seed` against a scratch node whose agent path pointed at a missing file, so no job ran.
- Mocks: `pages/factory/long` shows Show more and the done total; the Job list design-system page documents paging and virtualization.

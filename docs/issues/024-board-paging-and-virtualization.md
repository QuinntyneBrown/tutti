# 024 — Done-column paging and board virtualization

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

The board stays fast with 1,000 jobs: Done shows the 50 newest with **Show more**, long columns are virtualized, and the bundle stays under budget.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-036](../specs/L2.md#l2-036-job-board) — Job board (AC3)
- [L2-052](../specs/L2.md#l2-052-web-ui-performance) — Web UI performance (AC1-AC2)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/job-board/README.md`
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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

# 023 — Job board

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 4 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

The board shows Blocked, Queued, Running and Done columns of job cards, with search and kind filters, live timers and the empty state, matching the factory page mocks.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list (AC1, AC2, AC4)

## Design

- [Detailed design](../detailed-designs/web-ui/job-board/README.md)
- Mocks: `docs/mocks/pages/factory`

## Depends on

- [022 — Client real-time service and stores](022-client-realtime-service.md)

## Scope

- Job card (title, kind, priority, node, attempt, timer) and column components from the design system.
- Search and kind filters kept in the URL; result count.
- Default, loading, empty, error, no-results and long states.

## Out of scope

- Done paging and virtualization (slice 024).
- XS-SM layouts (slice 079).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-036 AC1, AC2, AC4 as component tests against a fake store, plus one end-to-end test against the in-process node.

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

- Magic Patterns: the Factory screen's jobs list (status tabs, search, kind select, rows with KindTag, PriorityTag and StatusTrack) is the design; it replaces the four-column board, and L2-036's columns become the tabs, the sort order and the track.
- Mocks: `pages/factory` default, edge, long, offline, empty, loading and no-results now show the job list; the region contents of Computers (peer cards) still wait for the computers slices.
- Design system: new [Job list](../design-system/components/job-list.html) page with `.status-tabs`, `.job-search`, `.job-list`, `.job-row`, `.kind-tag`, `.priority-tag` and `.status-track`; the Job board page is marked superseded.
- End-to-end: `JobBoardContractTests` pins the `/api/jobs` and `/api/node` fields the list uses. The API omits null fields, so the client types them as optional.

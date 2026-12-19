# 023 — Job board

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 4 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

The board shows Blocked, Queued, Running and Done columns of job cards, with search and kind filters, live timers and the empty state, matching the factory page mocks.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-036](../specs/L2.md#l2-036-job-board) — Job board (AC1, AC2, AC4)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/job-board/README.md`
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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

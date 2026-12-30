# 416 — Measure historical slot utilization

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

## Goal

Record capacity transitions and report occupied and available slot-hours per computer and factory. Separate downtime and mark missing coverage including dates before recording began.

## Requirements

- [L2-327](../specs/L2.md#l2-327-slot-history) — Slot history

## Design

[Detailed design](../detailed-designs/web-ui/gantt/README.md) · [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=maRSSbHQcq6ok5nMiQoXNw) · [Mocks](../mocks/pages/gantt/forecast.html)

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

Part of [414 — Factory Gantt and capacity planning](414-factory-gantt.md).

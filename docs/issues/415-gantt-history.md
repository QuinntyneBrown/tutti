# 415 — Inspect job history in a full-screen Gantt chart

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

## Goal

Choose a time window and inspect actual attempts by computer in the factory UI or full screen.

## Requirements

- [L2-326](../specs/L2.md#l2-326-factory-gantt-history) — Historical execution

## Design

- [Historical Gantt](../detailed-designs/web-ui/gantt/README.md)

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

[Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=bghAF2ccy4pxD2b9ey6dpf) · [Mocks](../mocks/pages/gantt/default.html). Use the shared page bar with its full screen icon and theme switch. The prototype state selector is only for design review.

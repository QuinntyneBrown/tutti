# 418 — Forecast the job queue

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

## Goal

Simulate the worker without dispatching. Respect priority, prerequisites, retry times, local restrictions, capabilities, holds, agent and computer readiness. Display projected intervals per slot, patterned estimates, a Now marker and blockers. Refresh on changes.

## Requirements

- [L2-329](../specs/L2.md#l2-329-queue-forecast) — Queue forecast

## Design

[Detailed design](../detailed-designs/web-ui/gantt/README.md) · [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=maRSSbHQcq6ok5nMiQoXNw) · [Mocks](../mocks/pages/gantt/forecast.html)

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

## Notes

Part of [414 — Factory Gantt and capacity planning](414-factory-gantt.md).

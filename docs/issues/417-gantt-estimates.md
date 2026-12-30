# 417 — Estimate execution times

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

## Goal

Use comparable successful attempts by step, repository, agent and computer, widening to broader medians then a labelled configurable default. Show confidence, provenance and remaining time for running work.

## Requirements

- [L2-328](../specs/L2.md#l2-328-duration-estimates) — Duration estimates

## Design

[Detailed design](../detailed-designs/web-ui/gantt/README.md)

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

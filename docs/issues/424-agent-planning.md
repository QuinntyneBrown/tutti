# 424 — Agent planning and recovery

**Status:** Open · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Give local owner agents a machine-readable history, forecast, diagnosis and recovery command.

## Requirements

- [L2-333](../specs/L2.md#l2-333-agent-planning-and-recovery) — Agent planning and recovery

## Design

[Detailed design](../detailed-designs/observability/factory-recovery/README.md)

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

Part of [422](422-agent-operations.md). Report gaps, job outcomes, worker readiness and blockers. Size batches of approved work, use bounded diagnostics repair on request, then recheck. Never retry jobs or submit unapproved work. Compare throughput on comparable windows and report insufficient evidence for an unmeasured gain.

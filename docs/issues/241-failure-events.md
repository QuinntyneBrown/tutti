# 241 — Emit one event per failure occurrence

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Operators can correlate a failure with the affected node and job.

## Requirements

- [L2-241 — Emit one event per failure occurrence](../specs/L2.md#l2-241-emit-one-event-per-failure-occurrence)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md#emit-one-event-per-failure-occurrence)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI changes
- [x] 4. HTML mocks match the design (UI) — N/A, no UI changes
- [x] 5. Design system updated (UI) — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing (`TelemetryFailureEventsTests`, telemetry suite and `Tutti.Node.Tests` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The [loopback test](../../backend/tests/Tutti.Acceptance/FailureEventTests.cs) checks transitions between ticks, attempt and command correlation, peer delivery failures and fixed reasons. No UI changes. J17 effort remains 47 days.

Emit one JobFailed, NodeFailed, NetworkFailed or CommandFailed event per distinct occurrence. Include event ID, UTC timestamp, node, operation, related IDs, severity, error code and sanitized reason. Suppress repeats while the same fault persists. A recurrence after recovery gets a new ID. Never replay failures on cyclic ticks. UDP delivery is best effort.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)

# 241 — Emit one event per failure occurrence

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Operators can correlate a failure with the affected node and job.

## Requirements

- To be added (L2-NNN)

## Design

- To be written.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, no UI changes
- [ ] 4. HTML mocks match the design (UI) — N/A, no UI changes
- [ ] 5. Design system updated (UI) — N/A, no UI changes
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Emit one JobFailed, NodeFailed, NetworkFailed or CommandFailed event per distinct occurrence. Include event ID, UTC timestamp, node, operation, related IDs, severity, error code and sanitized reason. Suppress repeats while the same fault persists. A recurrence after recovery gets a new ID. Never replay failures on cyclic ticks. UDP delivery is best effort.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)

# 243 — Expose node operations as telecommands

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Operators can start or stop a node, connect to a network and claim a specific job.

## Requirements

- [L2-243](../specs/L2.md#l2-243-expose-node-operations-as-telecommands)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI changes
- [x] 4. HTML mocks match the design (UI) — N/A, no UI changes
- [x] 5. Design system updated (UI) — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Inventory all supported node operations and map each to a typed command with parameters and permissions. Include StartNode, StopNode, Connect, Disconnect, PickUpJob and supported job controls. Keep a supervisor reachable while the worker is stopped. Honor ownership and eligibility checks. Complete pickup on confirmed claim and track subsequent execution through job telemetry.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)

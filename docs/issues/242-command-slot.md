# 242 — Accept one command and reject concurrent requests

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Callers receive an immediate busy response while a node handles another command.

## Requirements

- [L2-242](../specs/L2.md#l2-242-accept-one-command-and-reject-concurrent-requests)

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

Authenticate and authorize senders, validate parameters and prevent replay. Reserve one slot atomically across all senders, including queued and executing work. Reject additional requests with Busy immediately. No waiting backlog. Correlate acceptance, rejection and terminal outcomes by command ID. Prevent duplicate execution. Release only after completion or confirmed cancellation, including error and timeout handling.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)

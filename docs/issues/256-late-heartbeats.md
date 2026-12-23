# 256 — Detect late heartbeats after lease expiry without reopening jobs

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

A partitioned worker can keep sending heartbeats after observers fail its last attempt. On reconnect, prove those events arrive without reviving the job or spending another attempt.

## Requirements

- [L2-025 AC7](../specs/L2.md) — Late heartbeat after final expiry

## Design

- [Detailed design](../detailed-designs/lifecycle/lease/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns N/A — network regression only, no UI changes.
- [x] 4. HTML mocks N/A — network regression only, no UI changes.
- [x] 5. Design system N/A — network regression only, no UI changes.
- [x] 6. Detailed design written
- [x] 7. Existing behavior verified by regression and mutation test, `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The existing terminal-state guard already handles this case. The seeded three-peer test isolates the worker, waits for final expiry and identifies a later heartbeat by its ledger timestamp. After healing, both observers must receive that exact event. All three peers must agree on the original failure with one attempt and no requeue. The worker must stop.

A temporary change that reopened failed jobs on heartbeat made the new assertion fail with Running instead of Failed. Restoring the original reducer preserves all production behavior and timeouts. Validation covers all seven LeaseTests and the repository pre-push suite.

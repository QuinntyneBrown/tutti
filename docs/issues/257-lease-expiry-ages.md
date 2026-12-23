# 257 — Report heartbeat and announcement ages on lease expiry

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

When ledger traffic stalls while announcements continue, the expiry warning gives no indication of which signal stopped first. Show both ages so operators can diagnose a requeue or final failure.

## Requirements

- [L2-025 AC8](../specs/L2.md#l2-025-lease-and-job-heartbeat) — lease expiry diagnostics

## Design

- [Detailed design](../detailed-designs/lifecycle/lease/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend logs only. Magic Patterns design confirmed (UI)
- [x] 4. N/A — backend logs only. HTML mocks match the design (UI)
- [x] 5. N/A — backend logs only. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The observer logs both ages in milliseconds and whether the announcement listed the job. A rejected packet can update the peer timestamp, so an incompatible peer has no usable announcement age. Lease timing and recovery rules are unchanged.

The requeue test failed on the old warning and now checks the difference between the two ages against the simulated timestamps. The last-attempt test caught a rejected packet being counted as an announcement. Both regressions passed alongside the remaining lease tests and the repository pre-push suite.

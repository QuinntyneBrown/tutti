# 405 — Prevent stale claims from bypassing retry delays

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 3 days

## Goal

Keep a failed checkout eligible for one real retry at the scheduled time when peers receive events out of order.

## Requirements

- [L2-270](../specs/L2.md#l2-270-automatic-retries) — Automatic retries
- [L2-023](../specs/L2.md#l2-023-claim-protocol) — Claim protocol
- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — Lease and job heartbeat

## Design

- [Detailed design](../detailed-designs/ledger/job-state/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A — backend only)
- [x] 4. HTML mocks match the design (N/A — backend only)
- [x] 5. Design system updated (N/A — backend only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

On 2026-12-29 UTC, job dc5e4ecc had two checkout failures on M5. The second JobRequeued at 22:47:57 set NotBefore to 22:50:16. Another peer’s JobClaimed at 22:48:06 cleared that delay. At 22:54:55 the observer still showed Running with no JobStarted or heartbeat after the claim. The worker checks WaitsUntil locally, but JobState accepts a claim against any queued state.

1. Replay those events with the retry arriving late and in order. Require the same result on every replica. Include clock skew and manual retries.
2. Bind claims to the eligible retry attempt so an obsolete claim cannot erase a later backoff. Reconcile with the actual runner before starting replacement work. Preserve explicit cancellation and terminal outcomes.
3. Verify one valid start when due, no duplicate side effects, accurate attempt counts and recovery with automatic lease expiry disabled.

The early claim replay turned Queued into Running before this change. The new fixture covers reversed arrival, duplicate claims, stale generation, hold, due time and cancellation. Thirty targeted tests passed, including automatic retry, claim protocol, job state and startup recovery.

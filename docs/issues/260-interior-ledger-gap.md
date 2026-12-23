# 260 — Repair an interior ledger sequence gap

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 0.5 days

## Goal

Recover a missed job even when a later job from the same origin has already arrived.

## Requirements

- [L2-017](../specs/L2.md) — AC4, interior sequence gap

## Design

- [Detailed design](../detailed-designs/ledger/anti-entropy/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A (backend test only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (backend test only) — HTML mocks match the design (UI)
- [x] 5. N/A (backend test only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

If a replica treated its highest sequence as contiguous, receiving event 3 would hide a missing event 2 indefinitely. The existing implementation already tracks the contiguous prefix. The new two-node test seeds the ledgers directly to exclude multicast retries and blocks requests from B to A until B reports the gap.

With the return path held closed, the test timed out waiting for event 2. Restoring the path after observing the pending range lets B recover the missing job, clear the request and match A’s digest with exactly the three original jobs in order. All seven AntiEntropy tests passed. Production timeouts and admission checks are unchanged.

# 404 — Make ledger repair advance across interrupted batches

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Keep dependency changes flowing to workers when a large ledger repair repeatedly loses its connection.

## Requirements

- [L2-017](../specs/L2.md#l2-017-anti-entropy-reconciliation) — Anti-entropy reconciliation
- [L2-104](../specs/L2.md#l2-104-resume-stalled-ledger-transfers) — Resume stalled ledger transfers
- [L2-015](../specs/L2.md#l2-015-chunked-payload-transfer) — Chunked payload transfer
- [L2-045](../specs/L2.md#l2-045-packet-loss-tolerance) — Packet-loss tolerance

## Design

- [Detailed design](../detailed-designs/ledger/anti-entropy/README.md)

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

On 2026-12-29 UTC the Mac prepared 1,486 events for M5 at 22:45:27 and 1,538 at 22:49:36. Both attempts ended in PeerUnreachable. The other peer showed the same pattern (1,487 then 1,537). The audit in [406](406-ready-job-claim.md) remained queued throughout. The log in AntiEntropy.ServeAsync says “Served” before sending any batch, so these counts establish attempted volume only.

1. Replay a growing 1,500-event gap to two peers. Interrupt the first large batch repeatedly while allowing small transfers and heartbeats through.
2. On repeated failure, reduce the repair unit within protocol limits so a verified prefix can commit. Resume at the first missing sequence and restore normal sizing after progress. Bound retries and concurrent transfers.
3. Distinguish prepared, transferred and applied ranges in diagnostics. Record bytes retransmitted and time to first contiguous advance. Avoid logging payloads.
4. Verify progress under intermittent loss, convergence within 10 seconds after a healthy link returns in the fixture, no duplicate execution, and no local-only events on the wire.

Verified 1,501 events with a repeated prefix, separate per-peer limits, durable partial application and convergence within ten simulated seconds after restoration. The loss fixture checks retransmitted payload bytes. Separate 7,507-event and local-only tests cover backoff and isolation.

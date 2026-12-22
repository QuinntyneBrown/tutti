# 191 — Resume stalled ledger transfers

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Make a stalled sync visible and resume from the last confirmed range without flooding Wi-Fi.

## Requirements

- [L2-104](../specs/L2.md#l2-104-resume-stalled-ledger-transfers) — Resume stalled ledger transfers
- [L2-015](../specs/L2.md#l2-015-chunked-payload-transfer) — Chunked payload transfer
- [L2-017](../specs/L2.md#l2-017-anti-entropy-reconciliation) — Anti-entropy reconciliation
- [L2-045](../specs/L2.md#l2-045-packet-loss-tolerance) — Packet-loss tolerance

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/ledger/anti-entropy/README.md)

## Acceptance criteria

1. Show the peer, origin, contiguous sequence, outstanding range, age of last progress and retry count. Distinguish an idle ledger from repeated timeouts.
2. Coalesce overlapping requests, bound batch size and concurrency, back off on no progress and resume on verified progress. Preserve deterministic event application.
3. Replay the 7,507-event incident with lost acknowledgements, duplicates and restart. Assert eventual convergence, bounded sends and no duplicate job runs.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 4. HTML mocks match the design (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 5. Design system updated (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [187 — Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md).

Dependencies — [188 — Explain why a computer cannot take work](188-factory-diagnostics.md).

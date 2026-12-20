# 069 — Ledger retention and compaction

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Terminal jobs older than the retention period are compacted to one snapshot event each, and every node converges on the same snapshots.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-019](../specs/L2.md#l2-019-ledger-retention) — Ledger retention (AC1; AC2 lands with slice 062)

## Design

- Detailed design to write: `docs/detailed-designs/ledger/retention/README.md`

## Depends on

- [045 — Anti-entropy reconciliation](045-anti-entropy.md)

## Scope

- `JobSnapshot` event, compaction job, retention setting (1-365 days).
- Digest handling so compacted ranges are not re-requested.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-019 AC1.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Each node compacts on its own, hourly, building `JobSnapshot` only from the job's events, so nodes holding the same events write identical snapshots. The snapshot takes the place of the job's `JobCreated` and lists the ranges it replaces in `ledger_covered`. The digest counts those ranges as held, `Range` serves the covering snapshot, and `AppendNext` never reuses a replaced sequence.
- Retention is the node setting `retentionDays` (1-365, default 30), read and written through `/api/node/settings`. No settings drawer field yet: adding one is UI work (design first), for a later slice.

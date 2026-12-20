# 069 — Ledger retention and compaction

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

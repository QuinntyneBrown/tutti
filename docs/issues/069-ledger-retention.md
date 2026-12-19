# 069 — Ledger retention and compaction

**Status:** Open · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Terminal jobs older than the retention period are compacted to one snapshot event each, and every node converges on the same snapshots.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-016 — Ledger retention (AC1; AC2 lands with slice 062)

## Design

- Detailed design to write: `docs/detailed-designs/ledger/retention/README.md`

## Depends on

- [045 — Anti-entropy reconciliation](045-anti-entropy.md)

## Scope

- `JobSnapshot` event, compaction job, retention setting (1-365 days).
- Digest handling so compacted ranges are not re-requested.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-016 AC1.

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

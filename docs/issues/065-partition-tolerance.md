# 065 — Partition tolerance and claim conflicts

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J15 · **Effort:** 4 days

Epic: [064 — Network resilience](064-epic-network-resilience.md)

## Goal

Both sides of a partition keep working, and when it heals every node shows the same jobs and the losing duplicate run is stopped within 5 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-043](../specs/L2.md#l2-043-partition-tolerance) — Partition tolerance (AC1-AC2)
- [L2-023](../specs/L2.md#l2-023-claim-protocol) — Claim protocol (AC4)
- [L2-057](../specs/L2.md#l2-057-test-seams) — Test seams (AC2)

## Design

- Detailed design to write: `docs/detailed-designs/resilience/partitions/README.md`

## Depends on

- [045 — Anti-entropy reconciliation](045-anti-entropy.md)
- [056 — Lease, heartbeat and requeue](056-lease-and-heartbeat.md)

## Scope

- Claim conflict resolution on merge with `JobSuperseded` for the losing run.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-043 AC1-AC2; L2-023 AC4; L2-057 AC2.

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

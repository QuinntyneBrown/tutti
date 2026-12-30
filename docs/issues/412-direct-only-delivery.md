# 412 — Verify job delivery when only direct announcements arrive

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Keep eligible workers aware of new jobs and completed prerequisites when group delivery fails but direct communication remains usable.

## Requirements

- [L2-017](../specs/L2.md#l2-017-anti-entropy-reconciliation) — Anti-entropy reconciliation
- [L2-050](../specs/L2.md#l2-050-latency-targets) — Latency targets
- [L2-102](../specs/L2.md#l2-102-diagnose-one-way-discovery-and-blocked-replies) — Diagnose one-way discovery and blocked replies
- [L2-260](../specs/L2.md#l2-260-this-computer-only) — This computer only

## Design

- [Detailed design](../detailed-designs/ledger/replication/README.md)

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

Part of [410](410-factory-coordination.md). See the [investigation plan](../three-computer-coordination-plan.md).

On 2026-12-29 at 23:30:43 UTC both peers appeared online with direct-only paths at the Mac. This snapshot motivates a reproduction. It does not establish that the earlier missing claims were caused by multicast loss.

1. Drop group traffic in one direction in a three-node test. Retain direct announcements, then vary directed transfer availability independently. Compare a missing creation with a missing completion.
2. Capture receiver sequence, apply time and eligibility for small events and oversized jobs while an unrelated historical range is repairing. Use [404](404-ledger-repair-progress.md) for interrupted batch recovery.
3. If the healthy direct path cannot meet delivery targets, repair missing events with bounded traffic using existing authenticated channels. Assert convergence, deduplication, claim arbitration and local-only isolation. If delivery is timely, attach the evidence and route the delay to [406](406-ready-job-claim.md).

The three-node One_way_group_loss_does_not_delay_creation_or_dependency_release test missed the one-second creation budget before the change. With one directed copy it meets both budgets. The 22 replication, repair and claim tests passed. This reproduces a delivery failure mode without proving that every production delay had this cause.

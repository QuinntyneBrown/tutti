# 410 — Restore prompt dispatch across three computers

**Status:** Open · **Type:** Epic · **Journey:** J12 · **Effort:** 26 days

## Goal

Find where eligible work loses time and restore prompt handoffs without duplicate execution. Compare verified outcomes against the same tasks in a single terminal.

## Investigation and exit criteria

Follow the [three-computer coordination plan](../three-computer-coordination-plan.md). Capture the first divergent event on all three nodes, reproduce it in isolation and attach before and after timings. The effort is the sum of the investigation and repair slices. Close an unsupported hypothesis with evidence instead of implementing a speculative change.

## Requirements

- [L2-017](../specs/L2.md#l2-017-anti-entropy-reconciliation) — Anti-entropy reconciliation
- [L2-023](../specs/L2.md#l2-023-claim-protocol) — Claim protocol
- [L2-032](../specs/L2.md#l2-032-job-dependencies) — Job dependencies
- [L2-050](../specs/L2.md#l2-050-latency-targets) — Latency targets

## Design

- [Performance](../detailed-designs/observability/performance/README.md)
- [Claim protocol](../detailed-designs/scheduling/claim-protocol/README.md)
- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)

## Slices

- [x] [421 — Release the Mac deployment lock after installation](421-deploy-lock-inheritance.md)
- [x] [413 — Admit valid workflow file dependencies on peers](413-workflow-input-replication.md)
- [x] [409 — Separate dependency waits from dispatch and restart delays](409-dispatch-timing.md)
- [x] [412 — Verify job delivery when only direct announcements arrive](412-direct-only-delivery.md)
- [x] [404 — Make ledger repair advance across interrupted batches](404-ledger-repair-progress.md)
- [x] [406 — Recover ready jobs that receive no claim](406-ready-job-claim.md)
- [x] [411 — Locate and reduce delays between claim and agent start](411-workspace-start-delay.md)
- [x] [405 — Prevent stale claims from bypassing retry delays](405-stale-retry-claims.md)
- [x] [407 — Exclude draining workers from queue availability](407-draining-worker-capacity.md)
- [x] [408 — Reconcile pending cancellation when a worker reconnects](408-offline-cancellation.md)

## Evidence and remaining verification

The [validation table](../three-computer-coordination-plan.md#validation-on-30-december) covers 400 warm handoffs. The 500-event recovery test checks what the sender learns from the receiver’s next digest. Both online peers reported the full Mac sequence 42758 twice. See [live evidence and 90 fault trials](../three-computer-coordination-plan.md#live-confirmation-at-0045-utc).

The ten implementation slices are complete. The original Windows logs, paired real provider runs and cold trials on each OS remain unverified. The synthetic fixture cannot establish real-workflow parity.

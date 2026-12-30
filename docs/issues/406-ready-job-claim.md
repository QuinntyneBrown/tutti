# 406 — Recover ready jobs that receive no claim

**Status:** Completed · **Type:** Slice · **Journey:** J12 · **Effort:** 3 days

## Goal

Start a ready workflow step promptly when an eligible peer is idle, even while the submitting computer waits for an update.

## Requirements

- [L2-032](../specs/L2.md#l2-032-job-dependencies) — Job dependencies
- [L2-023](../specs/L2.md#l2-023-claim-protocol) — Claim protocol
- [L2-050](../specs/L2.md#l2-050-latency-targets) — Latency targets
- [L2-279](../specs/L2.md#l2-279-updates-wait-for-running-jobs) — Updates wait for running jobs

## Design

- [Detailed design](../detailed-designs/scheduling/claim-protocol/README.md)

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

On 2026-12-29 UTC the inventory step finished at 22:36:13. At 22:44:55 its audit (d4853b56) was still Queued, 522 seconds later. At 22:45:43 the local events contained only JobCreated. Two accepting peers advertised 2 and 7 free slots. The submitter was draining. Advertised capacity does not establish that either peer saw the dependency finish.

1. Reproduce with a balanced, file-consuming successor, a draining submitter and two peers. Test missed completion delivery separately from a missed scheduler wake.
2. Record readiness, peer receipt, first intent and start times. Reconcile missing state or wake the eligible worker on a bounded retry, without resubmitting the job.
3. With state present, meet the L2-050 p95 target of 2 seconds from eligibility with a free slot. Compare against the same two no-op steps run serially on one machine. Report replication delay separately.
4. Assert one execution after duplicate notifications. Respect local-only placement, input readiness, holds, retry delays and claim arbitration.

The audit eventually started on the Mac at 22:57:11, 1,258 seconds after eligibility, and ran for only 67 seconds. A second cross-node handoff (de73e1d3) took 435 seconds. Both started shortly after the Mac finished draining and updated to 0.1.315.

Observed 42d49028 start 44.5 seconds after its last prerequisite cleared on 2026-12-29 UTC. Check slot availability and replication before attributing this delay to scheduling.

The disappearing-claimant fixture failed with zero starts by the deadline, then passed with exactly one start after the expiry wake. The existing one-second real-time scan remains a fallback. This bounds a missed wake in node time and does not on its own explain a twenty-minute production delay.

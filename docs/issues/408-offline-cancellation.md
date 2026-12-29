# 408 — Reconcile pending cancellation when a worker reconnects

**Status:** Open · **Type:** Slice · **Journey:** J11 · **Effort:** 3 days

## Goal

Show when cancellation is waiting for an offline computer, and finish cancellation promptly when that computer returns.

## Requirements

- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry
- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — Lease and job heartbeat
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer

## Design

- [Detailed design](../detailed-designs/lifecycle/cancel/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

On 2026-12-29 at 22:59:30 UTC the factory recorded JobCancelRequested for dc5e4ecc. Its two blocked successors cancelled immediately. At 23:04:55 the assigned computer was offline and the board still counted the job as Running. No JobStarted appeared after the claim described in [405](405-stale-retry-claims.md).

1. Distinguish cancellation requested, runner unreachable and confirmed stop in job detail and workflow totals. Include request age and last runner evidence. Do not infer that a process stopped from silence.
2. Reconcile outstanding cancellations on reconnect or restart before resuming work. Handle both a live process tree and a claim that never started. Confirm ownership and record a single terminal result when safe.
3. Test duplicate requests, delayed completion, a partition and worker restart with lease expiry disabled. Preserve valid terminal results, prevent retries after cancellation and meet the 7-second target once communication is restored.

At 2026-12-29T23:25:11+00:00 the observer first confirmed dc5e4ecc was Failed following the cancellation request.

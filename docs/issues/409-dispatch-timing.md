# 409 — Separate dependency waits from dispatch and restart delays

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Let operators compare Tutti with sequential terminal execution by measuring the time a ready job spends waiting for a worker separately from prerequisite execution and restart recovery.

## Requirements

- [L2-240](../specs/L2.md#l2-240-report-current-work-timing-and-results) — Report current work, timing and results
- [L2-032](../specs/L2.md#l2-032-job-dependencies) — Job dependencies
- [L2-050](../specs/L2.md#l2-050-latency-targets) — Latency targets

## Design

- [Detailed design](../detailed-designs/telemetry/observe-and-command/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A — telemetry only)
- [x] 4. HTML mocks match the design (N/A — telemetry only)
- [x] 5. Design system updated (N/A — telemetry only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

On 2026-12-29 UTC, de73e1d3 was created at 22:35:11, became ready at 22:50:18 and started at 22:57:32. The first 15 minutes belonged to its prerequisite. WorkSource calculates queueDelayMs from the claim and the latest applicable requeue or creation time. A first claim can therefore include the entire dependency wait.

The 0.1.316 installer logged an immediate installation request. At 23:19:39 the node requeued de73e1d3 and d3fa7597. Both were reclaimed at 23:19:45. This six-second interval measures restart recovery. See [406](406-ready-job-claim.md) for the initial handoff.

1. Replay both attempts and report prerequisite time, eligible-to-claim time, claim-to-start time and recovery separately. Keep existing telemetry consumers compatible.
2. Test fan-in, delayed replication, retry backoff and holds. If evidence is incomplete, report timing as unknown. Never count prior execution as queue delay.
3. Compare p50 and p95 handoffs for a pair of no-op steps in a terminal, on one node and across two peers with free slots. Report the sample size and isolate checkout time.

The telemetry behavior is covered by TelemetryWorkTests.CheckFanInAndRetryTiming. Cross-topology performance measurements remain an epic 410 release gate.

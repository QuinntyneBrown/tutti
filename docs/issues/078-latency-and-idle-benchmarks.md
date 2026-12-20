# 078 — Latency and idle resource benchmarks

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 4 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

Repeatable benchmarks show p95 propagation and claim-to-start within target on 32 simulated nodes, list queries within 150 ms at 10,000 jobs, and an idle node within its CPU, memory and network budget.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-050](../specs/L2.md#l2-050-latency-targets) — Latency targets (AC1-AC2)
- [L2-051](../specs/L2.md#l2-051-idle-resource-use) — Idle resource use (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/observability/performance/README.md`

## Depends on

- [068 — Convergence under packet loss](068-packet-loss-convergence.md)
- [012 — Query jobs and job history](012-query-jobs.md)

## Scope

- Benchmark project and a `npm run bench` script; results recorded in the detailed design.
- Fix hot spots found, each in its own commit.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-050 AC1-AC2; L2-051 AC1.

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

- Taken by stream A, which had finished its own slices; it was unclaimed and ready.
- `backend/tests/Tutti.Benchmarks` runs only with `TUTTI_BENCH=1`. `npm run bench` sets it, runs each benchmark class in its own process, and prints `backend/bench-results/*.json`.
- Tests first:
  - The first run passed AC2 (p95 15 ms).
  - It failed AC1: p95 propagation was 2.1 s, and p95 claim-to-start 16.5 s.
  - Idle CPU looked high (3.3 % per node), but the latency benchmark was running alongside it. Parallel runs are now off.
- Hot spots fixed, each in its own commit:
  1. **Claim herd.** Every free node sent an intent for each new job, and the losers held their slot for the 300 ms window. The mesh started about one job per window. Now `ClaimStagger` ranks the nodes for each job by rendezvous hash, at 50 ms per rank, and a node withdraws as soon as an earlier intent is seen. `ClaimStaggerTests` (acceptance) failed with 7 intents for one job before the change. Claim-to-start p95 went to 459 ms.
  2. **Lost events waited for anti-entropy.** Every event is now sent twice, 60 ms apart (claims stay at 3 copies). Propagation p95 went to 80 ms. Two tests assumed a single copy, and were adjusted:
     - `LeaseTests` waited for b to have no runs. b now hears of the requeue sooner and may claim the job afresh. The test now waits for the stale run's stop.
     - `AntiEntropyTests` keeps the drop rule until the second copies have gone out.
- The benchmark drives node time no faster than real time (`TUTTI_BENCH_STEP_DELAY_MS`, default 20), so 32 nodes sharing one CPU are not penalised for node time racing ahead.

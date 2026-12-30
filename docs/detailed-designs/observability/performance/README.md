# Performance benchmarks

## Overview

Repeatable benchmarks check the latency and idle targets: propagation and claim-to-start on 32 nodes, the job list at 10,000 jobs, and an idle node's CPU, memory and traffic. They run with `npm run bench`, take about ten minutes, and are kept out of `npm test`. The first runs found two hot spots, both in how a factory schedules work, and both are fixed: claims are now spread across the nodes, and every ledger event is sent twice.

- **node time**: the simulated clock (`FakeTimeProvider`) that every node in a benchmark shares; latencies are measured in it, so they do not depend on how fast the machine is
- **rank**: a node's place, for one job, in the order every node computes by rendezvous hash

## Description

- **`backend/tests/Tutti.Benchmarks`**:
  - It is an xUnit project that references the acceptance-test support (`TestNode`, `SimulatedNetwork`).
  - Each benchmark returns at once unless `TUTTI_BENCH=1`. Parallel runs are off.
  - `scripts/bench.mjs`, which is `npm run bench [-- <filter>]`, runs each class in its own process, so the idle memory figure is not inflated by the others. It prints `backend/bench-results/*.json`.
  - Settings: `TUTTI_BENCH_NODES` (32), `TUTTI_BENCH_JOBS` (1000), `TUTTI_BENCH_IDLE_SECONDS` (300), `TUTTI_BENCH_IDLE_NODES` (32), `TUTTI_BENCH_STEP_DELAY_MS` (20).
- **Mesh latency** (`LatencyBenchmarks.Propagation_and_claim_to_start_on_32_nodes`, L2-050 AC1):
  - Setup: 32 accepting nodes with 1 ms latency and 2 % loss. Each fake run takes 100 ms. 1000 jobs are posted to random nodes, 20 ms apart.
  - Propagation is the last node's first `JobChanged` for a job, minus the `202`.
  - Claim-to-start is `startedAt` minus the `202`. A slot is always free at that rate, so this can only overstate "from a slot opening".
  - Node time advances 20 ms per 20 ms of real time, so the CPU that 32 nodes share is not outrun.
  - It also reports where the time goes (202 to the first intent, to the claim, to the start) and the number of intents per job.
- **List query** (`First_page_of_jobs_with_10000_in_the_ledger`, L2-050 AC2): 10,000 `JobCreated` events, 5 warm-up calls, then 100 timed calls of `GET /api/jobs?limit=50` in real time.
- **Idle** (`IdleBenchmarks`, L2-051 AC1):
  - 32 nodes in one factory with no agents, and node time moved at the rate of real time. The mesh must be fully formed and settled before measuring for 5 minutes.
  - CPU is the process's processor time, divided by 32 for one node's share.
  - Memory is the peak working set of the whole process, all 32 nodes together, which is more than any one node uses.
  - Traffic is node 0's bytes on the simulated wire (`SimulatedNetwork.SentBytes`; a multicast counts once).
- **Fix 1: claim herd** (`ClaimStagger`, `JobWorker.PickNext` and `DecideAsync`):
  - Before, every free node sent an intent for the same new job. One won, and each loser held its only slot for the 300 ms claim window, so the factory started about one job per window.
  - Now each job ranks the online peers that accept work, have a free slot and have the job's capabilities. The rank is by a splitmix64-mixed score of (job ID, node ID), the same on every node. A node may try a job only 50 ms × its rank after the job became queued, at most 500 ms later, half the 1 s after which an intent counts as stale. The worker sets a timer for the next such moment.
  - A node in its claim window checks every 20 ms and withdraws as soon as a rival intent sorts first. A later intent can never make it win, so this is safe.
  - Busy, paused or not-yet-announced peers only cost the next node a step.
  - Without peers, the worker claims at once as before.
- **Fix 2: lost events** (`LedgerReplicator`):
  - With 2 % loss, one copy of a new job missed some peer for about half the jobs in a 32-node factory, and anti-entropy took seconds to repair it.
  - Every event is now sent twice, 60 ms apart (`EventCopies`); claim intents and claims are still sent three times. Copies are resealed and stored once.
  - Idle traffic is unchanged, because presence is not a ledger event.

### Results (2026-12-19, Windows 11 arm64, one process)

| Benchmark | Before the fixes | After | Target |
| --- | --- | --- | --- |
| Propagation p95 (32 nodes, 1000 jobs) | 2120 ms | 80 ms | ≤ 1000 ms |
| Claim-to-start p95 | 16 499 ms | 459 ms | ≤ 2000 ms |
| Intents per job (median) | 2 or more | 1 | — |
| `GET /api/jobs?limit=50` p95, 10,000 jobs | 15 ms | 14 ms | ≤ 150 ms |
| Idle CPU per node (5 min) | — | 0.09 % of a core | < 1 % |
| Idle memory, whole process with 32 nodes | — | 129 MB | < 200 MB |
| Idle outbound traffic per node | 59 B/s | 59 B/s | < 2 KB/s |

The breakdown after the fixes: 202 to the first intent took a p50 of 60 ms (p95 160 ms), the claim window took 300 ms, and the claim to the start took 0 ms.

- **Limits**: the peers are in the same process and the network is simulated. The figures cover the node's own work, not a real network stack or a cold start. The UI (`data-changed` within 250 ms) and `POST /api/jobs` targets are not benchmarked here.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-050`](../../../specs/L2.md#l2-050-latency-targets) | [`L1-015`](../../../specs/L1.md#l1-015-performance-and-scalability) | AC1: on 32 simulated nodes with 1 ms latency and 2 % loss, 1000 jobs: p95 propagation ≤ 1 s and p95 claim-to-start ≤ 2 s. AC2: with 10,000 jobs, `GET /api/jobs?limit=50` p95 ≤ 150 ms over 100 calls. |
| [`L2-051`](../../../specs/L2.md#l2-051-idle-resource-use) | [`L1-015`](../../../specs/L1.md#l1-015-performance-and-scalability) | AC1: an idle node with 31 peers, over 5 minutes: CPU below 1 % of a core, resident memory below 200 MB, outbound below 2 KB/s. |

## Diagrams

### System context

A developer runs the benchmarks; they leave figures this design quotes.

![System context — Performance benchmarks](diagrams/c4-context.png)

### Components

The benchmarks drive ordinary nodes through their API on a simulated network.

![Components — Performance benchmarks](diagrams/c4-component.png)

### Structure

The two fixes are a ranking helper for the worker and a copy count in replication.

![Structure — Performance benchmarks](diagrams/class.png)

### A staggered claim

The preferred node claims; the next one sees its intent before its own turn comes.

![A staggered claim — Performance benchmarks](diagrams/sequence-staggered-claim.png)

## Warm handoffs and fan-in (410)

Use an isolated TestNode mesh and a shared simulated clock. Wait for discovery and warm up once. Submit a chain through the owner API and observe receipt on every member. The first task establishes the baseline. For every following edge measure the start timestamp minus the parent's completion. Record negative values as failures. In a separate wave run three ten-second stub jobs and a short join. Verify all durable terminal events and exactly one start per job. Include every sample in the JSON report. A direct shell sleep control measures wall time separately. Neither measures real provider performance.

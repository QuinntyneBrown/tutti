# 078 — Latency and idle resource benchmarks

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 4 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

Repeatable benchmarks show p95 propagation and claim-to-start within target on 32 simulated nodes, list queries within 150 ms at 10,000 jobs, and an idle node within its CPU, memory and network budget.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-047 — Latency targets (AC1-AC2)
- L2-048 — Idle resource use (AC1)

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

- L2-047 AC1-AC2; L2-048 AC1.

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

# 077 — Health and metrics

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2.5 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

`/api/health` reports storage, mesh and agents, and `/api/metrics` exposes Prometheus counters for the mesh, jobs and the API.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics (AC1-AC2)

## Design

- Detailed design: [`docs/detailed-designs/observability/health-and-metrics/README.md`](../detailed-designs/observability/health-and-metrics/README.md)

## Depends on

- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)
- [014 — Agent profiles and CLI probe](014-agent-profiles-and-probe.md)

## Scope

- Health components and overall roll-up; `System.Diagnostics.Metrics` with a Prometheus exporter.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-054 AC1-AC2.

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

- 2026-12-19: completed. Acceptance tests: `backend/tests/Tutti.Acceptance/HealthAndMetricsTests.cs` (AC1; a healthy member with an agent and a peer; AC2 with 3 datagrams sealed under another factory's key; every series in the Prometheus text).
- No exporter package: the counters are `System.Diagnostics.Metrics` instruments, and `/api/metrics` renders their totals in the Prometheus text format itself, so the node gains no dependency.

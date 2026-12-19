# 008 — Test seams and the simulated network

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

Epic: [003 — Node foundation (walking skeleton)](003-epic-node-foundation.md)

## Goal

Tests can run many nodes in one process, with a fake clock, a fake agent runner and a simulated network that can drop, delay and partition datagrams, so no test opens a socket or starts a process.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-057](../specs/L2.md#l2-057-test-seams) — Test seams (AC1-AC2)

## Design

- [Detailed design](../detailed-designs/node-host/test-seams/README.md)

## Depends on

- [004 — Scaffold the node solution and test harness](004-scaffold-node-solution.md)

## Scope

- `IAgentRunner`, `IMeshTransport`, `IRealtimeNotifier`, `IWorkspaceProvider`, `ISecretStore` interfaces and `TimeProvider` use.
- In-memory fakes plus `SimulatedNetwork` (loss, latency, partitions, heal) and a `TestFactory` that boots N nodes.
- A guard that fails the test run if a child process is started or a real socket is opened.

## Out of scope

- Real UDP transport (slice 031).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-057 AC1: the suite passes with networking disabled and starts no child process.
- L2-057 AC2 is proven later by slice 065; here, two simulated nodes exchange one datagram through `SimulatedNetwork`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start — N/A: no journey (test infrastructure)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Instead of a process-level detector, real adapters call `RealWorldGuard.Check`, which loading `Tutti.Testing` blocks; `TestSeamsTests` checks every seam resolves to a fake in `TestNode`.
- The seam interfaces hold only what is known now; later slices extend them.

# 004 — Scaffold the node solution and test harness

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

Epic: [003 — Node foundation (walking skeleton)](003-epic-node-foundation.md)

## Goal

An empty .NET node service and Angular app live in the repository, and `npm test` runs the existing Node tests, `dotnet test` and the Angular unit tests in one command.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-057](../specs/L2.md#l2-057-test-seams) — Test seams (seams only: project layout that makes them possible)

## Design

- [Solution layout and test harness](../detailed-designs/node-host/solution-layout/README.md)
- [ADR-0001: Node stack and repository layout](../adr/general/0001-node-stack-and-repository-layout.md)

## Depends on

- Nothing; this slice can start at once.

## Scope

- ADR (recording-architecture-decisions) for .NET LTS + ASP.NET Core minimal APIs, Angular with signals, SQLite, xUnit, and the repository layout (`src/Tutti.Node`, `src/Tutti.Web`, `tests/Tutti.Node.Tests`, `tests/Tutti.Acceptance`).
- `npm test` runs `node --test`, `dotnet test` and `ng test` (headless) and fails if any of them fails.
- An acceptance test project with one trivial in-process test that uses `WebApplicationFactory`.
- Every acceptance test file starts with a `Traces to: L2-xxx` header comment (L2-057 AC3).

## Out of scope

- Any product behaviour.
- CI pipelines: there are none; `npm test` before push is the gate.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- `GET /api/ping` on the in-process host returns `200` (smoke test that proves the harness).

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start — N/A: no journey (developer tooling)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Angular 22 (the current major) was chosen over the CLI's installed 21; see ADR-0001.
- `npm test` now runs `scripts/test.mjs`, which needs `npm ci --prefix src/Tutti.Web` once.

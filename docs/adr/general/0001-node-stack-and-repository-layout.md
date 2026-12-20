# ADR-0001: Node stack and repository layout

**Date:** 2026-12-19
**Category:** general
**Status:** Accepted
**Deciders:** Quinntyne Brown, Claude

## Context

Tutti runs one node per computer: a background service that hosts a local API, a UDP peer-to-peer mesh, a job worker that drives an agent CLI, and the web UI ([L1-013](../../specs/L1.md)). The requirements already name .NET for the node, Angular for the UI, SQLite for local storage and Server-Sent Events for real-time updates. Every external dependency must sit behind an interface so tests run deterministically ([L1-019](../../specs/L1.md)).

The repository already holds Node-based tooling (the Issues Viewer) whose tests run with `node --test`, and the rule is that `npm test` runs before every push. It has no CI. So one command has to run every suite on Windows, macOS and Linux.

## Decision

- **Node:** ASP.NET Core minimal APIs on **.NET 10 LTS** (`backend/src/Tutti.Node`), with the SDK pinned in `backend/global.json` (feature roll-forward). The .NET code lives under `backend/`: projects in `backend/src`, test projects in `backend/tests`, and the solution at `backend/Tutti.slnx` (moved from the repository root by issue 082).
- **UI:** **Angular 22**, standalone components, zoneless, with signals, built with `@angular/build` and unit-tested with Vitest in jsdom. The UI is an Angular workspace in `frontend/` with two projects: the `tutti` application and the `components` library, imported as `@tutti/components` (moved from `src/Tutti.Web` by issue 081).
- **Storage:** SQLite through `Microsoft.Data.Sqlite` (WAL mode), added by slice 006.
- **JSON Schema:** `JsonSchema.Net` (MIT, draft 2020-12), added by slice 103 to check job output (L2-066); only `Jobs/OutputSchemas.cs` uses it.
- **Tests:** xUnit for .NET unit tests (`backend/tests/Tutti.Node.Tests`) and acceptance tests (`backend/tests/Tutti.Acceptance`, in-process through `WebApplicationFactory<Program>`). The Node tooling tests stay in `tests/*.test.mjs`.
- **One command:** `npm test` runs `scripts/test.mjs`, which runs the tooling tests, `dotnet test Tutti.slnx` in `backend/` and `ng test --watch=false` in turn, and fails if any fails. `node scripts/test.mjs dotnet` runs one suite.

## Options Considered

### Option 1: .NET 10 LTS + Angular 22 (chosen)
- **Pros:** matches the requirements; LTS support until late 2028; single self-contained executable per OS; first-class `TimeProvider`, `System.Threading.Channels`, UDP sockets and SSE.
- **Cons:** .NET 11 is newer, but it is a short-term release.

### Option 2: .NET 11 (STS)
- **Pros:** newest runtime features.
- **Cons:** support ends in 2028 before .NET 10's; test packages for it don't target .NET 10 tooling already installed.

### Option 3: Node.js for the node service as well
- **Pros:** one language with the tooling.
- **Cons:** goes against the requirements; weaker story for a long-running Windows/macOS user service and in-process crypto and UDP control.

## Consequences

### Positive
- Every slice can add an acceptance test that boots a real node in-process in milliseconds.
- Windows, macOS and Linux developers run the same `npm test`.

### Negative
- `npm test` now needs the .NET SDK and `npm ci` in `frontend`.
- Three toolchains to keep current.

### Risks
- The Angular test run adds seconds to every `npm test`; acceptable while under a minute.

## Implementation Notes

- New .NET packages are pinned to exact versions.
- The Angular build output will be copied into the node's `wwwroot` by slice 005.

## References

- [Detailed design: solution layout](../../detailed-designs/node-host/solution-layout/README.md)
- [Issue 004](../../issues/004-scaffold-node-solution.md)

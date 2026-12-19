# Solution layout and test harness

## Overview

Tutti runs one **node** on each computer: a .NET background service that hosts the local API, the peer-to-peer mesh, the job worker and the Angular web UI. This feature establishes the repository layout for the node and the UI, and a single command, `npm test`, that runs every automated test suite in the repository on Windows, macOS and Linux. Every later slice adds its acceptance tests to this harness, so the harness is the first increment of the walking skeleton.

- **suite** — one group of tests that a single tool runs: the tooling tests (`node --test`), the .NET tests (`dotnet test`) or the Angular unit tests (`ng test`).
- **acceptance test** — a test that exercises a running node through its public API and traces to one or more L2 requirements through a `Traces to:` header comment.
- **in-process node** — an instance of `Tutti.Node` hosted in memory by `WebApplicationFactory<Program>`, reachable through an in-memory `HttpClient` without opening a port.

The technology choices are recorded in [ADR-0001](../../../adr/general/0001-node-stack-and-repository-layout.md).

## Description

- **`backend/Tutti.slnx`** — the .NET solution. All .NET code lives under `backend/`: projects in `backend/src`, test projects in `backend/tests`. `backend/global.json` pins the .NET 10 SDK with feature roll-forward, and `scripts/test.mjs` runs `dotnet test` from `backend/` so the pin applies.
- **`backend/src/Tutti.Node`** — the ASP.NET Core minimal API host. `Program` builds the `WebApplication` and maps an `/api` route group. In this slice the group holds one endpoint, `GET /api/ping`, which answers `200 OK` and proves the host starts.
- **`frontend`** — the Angular 22 workspace (standalone components, zoneless change detection, signals). It holds two projects under `frontend/projects/`:
  - **`tutti-web`** — the application. The root `App` component renders the product name and a router outlet.
  - **`components`** — the shared component library, with the `tutti` selector prefix. The application imports it as `@tutti/components`, which `frontend/tsconfig.json` maps to the library's source, so the app needs no separate library build. `npm run build:components` packages it on its own into `frontend/dist/components`.

  `npm test` in `frontend` runs both projects' unit tests under Vitest in jsdom, so no browser is needed.
- **`backend/tests/Tutti.Acceptance`** — xUnit acceptance tests. `PingTests` hosts the node in-process through `WebApplicationFactory<Program>` and calls `/api/ping`.
- **`backend/tests/Tutti.Node.Tests`** — xUnit unit tests for node components; it references `Tutti.Node`.
- **`tests/*.test.mjs`** — the existing tooling tests. `traceability.test.mjs` checks that every `.cs` file under `backend/tests/Tutti.Acceptance` begins with a `// Traces to: L2-xxx` comment.
- **`scripts/test.mjs`** — the test runner behind `npm test`. It runs the three suites in order, streams their output, reports each failed suite, and exits with `1` if any suite fails. Arguments filter suites by name (`node scripts/test.mjs dotnet`). When `frontend/node_modules` is missing, the runner reports that `npm ci` is needed and counts the Angular suite as failed.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-057`](../../../specs/L2.md#l2-057-test-seams) | [`L1-019`](../../../specs/L1.md#l1-019-testability) | The backend shall define interfaces for every external dependency and use in-memory fakes in every automated test; each acceptance test file shall carry a `Traces to: L2-xxx` header. This feature implements acceptance criterion 3; criteria 1 and 2 follow in [issue 008](../../../issues/008-test-seams-and-simulated-network.md). |

## Diagrams

### System context

The developer runs `npm test` in the repository, which drives the .NET SDK and Node.js toolchains, and pushes to `main` only when every suite passes.

![C4 system context for the solution layout](diagrams/c4-context.png)

### Containers

The test runner runs the tooling tests, both .NET test projects and the Angular unit tests. The acceptance tests host `Tutti.Node` in-process rather than starting a process.

![C4 container view for the solution layout](diagrams/c4-container.png)

### Components

`PingTests` boots `Program` through `WebApplicationFactory<Program>` and calls the `/api/ping` endpoint; the traceability test reads the header of each acceptance test file.

![C4 component view for the solution layout](diagrams/c4-component.png)

### Class structure

The runner owns three suite definitions. The acceptance test depends on the test host, which boots the node's `Program`.

![Class structure for the solution layout](diagrams/class.png)

### Run npm test

`npm test` runs each suite in turn and reports success only when all three exit with `0`.

![Sequence for running npm test](diagrams/sequence-run-npm-test.png)

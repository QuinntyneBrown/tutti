# Test seams and the simulated network

## Overview

A Tutti node talks to the outside world in five ways: it starts agent CLI processes, sends and receives UDP datagrams, notifies connected UIs, creates job folders on disk and keeps the factory secret in the operating system's credential store. It also reads the clock everywhere. Tests that used the real versions would be slow, flaky, and could start real agents with the developer's credentials. This feature puts each of those dependencies behind an interface, provides in-memory fakes for every one, and adds a simulated network on which many nodes can run in one test process with controlled loss, latency and partitions.

- **seam** — an interface through which the node reaches an external dependency: `IAgentRunner`, `IMeshTransport`, `IRealtimeNotifier`, `IWorkspaceProvider`, `ISecretStore`, and .NET's `TimeProvider`
- **real adapter** — the production implementation of a seam, which starts a process, opens a socket or calls the credential store; each calls `RealWorldGuard.Check` first
- **fake** — an in-memory implementation of a seam in `backend/tests/Tutti.Testing`
- **simulated network** — `SimulatedNetwork`: an in-process network whose members are `IMeshTransport` fakes; delivery is repeatable for a given seed

## Description

- **Seams** (`backend/src/Tutti.Node/Seams/Seams.cs`) — the five interfaces, each with only the members the planned slices need first: `IMeshTransport` (local endpoint, multicast and unicast send, an async stream of `ReceivedDatagram`), `IAgentRunner` (`RunAsync(AgentRunRequest, onOutput)` returning `AgentRunResult`), `IRealtimeNotifier` (`Publish(scopes)`), `IWorkspaceProvider` (create and delete a job folder) and `ISecretStore` (read, write, delete a named secret). Later slices extend them when a requirement needs more.
- **`RealWorldGuard`** — a static switch. Every real adapter calls `Check(what)` before acting; when `Blocked` is set it throws `InvalidOperationException` naming what the test tried to use.
- **`TimeProvider`** — `NodeApp` registers `TimeProvider.System`; node code reads time, waits and timers only through it.
- **`Tutti.Testing`** (`backend/tests/Tutti.Testing`) — a class library referenced by both test projects:
  - `FakeAgentRunner` returns a scripted output and result per run (default: prints `done`, exits `0`) and records every request.
  - `FakeRealtimeNotifier`, `FakeWorkspaceProvider` (temporary folders) and `FakeSecretStore` (an in-memory dictionary).
  - `SimulatedNetwork(timeProvider, seed)` with `Join(name)`, `Leave(name)`, `LossRate`, `Latency`, `Partition(groups)`, `Heal()` and `DeliveredCount`. Multicast reaches every other reachable member; unicast reaches the member at the endpoint; loss is drawn per receiver from the seeded `Random`; latency uses timers from the injected clock, so tests advance a `FakeTimeProvider` instead of sleeping.
  - `TestServices.AddTuttiFakes()` replaces every seam in a service collection, including a `FakeTimeProvider`.
  - A module initializer sets `RealWorldGuard.Blocked` in any process that loads `Tutti.Testing`.
- **`TestNode`** (`backend/tests/Tutti.Acceptance/Support/TestNode.cs`) — the in-process node used by acceptance tests calls `AddTuttiFakes()`, so every acceptance test runs on fakes.
- **Windows test isolation** — both installer suites supply a `Stop-TuttiTray` function before loading the installer, alongside their Task Scheduler and user PATH substitutes. The real function owns the named event and the process wait. The tests record the quit request and check its order against the task removal.
- **Host disposal** — the host owns its singleton `NodeDatabase`. On disposal, `SqliteConnection.ClearPool` releases the handles for that database's connection string. Other hosts retain their pools. This lets tests inspect the files and clean up the directory immediately on Windows.
- **Cross-platform checks** — normalize line endings before comparing CLI diagnostics and locating a Markdown heading. Advance simulated retries by 200 ms, the smallest protocol interval, so the Windows timer tick leaves time for delivery within the existing one-second limit.
- **Client examples** — run the scripts against the local test gateway. On Windows, select the installed Python interpreter and Bash from the test path. Pass the Windows system, browser cache and temporary directory locations through the example environment so child processes can start with the test credentials.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-057 AC4–7](../../../specs/L2.md#l2-057-test-seams) | [L1-019](../../../specs/L1.md#l1-019-testability) | Windows tests simulate tray shutdown, release temporary databases, account for platform line endings and clocks, and run examples with isolated credentials. |
| [`L2-057`](../../../../docs/specs/L2.md#l2-057-test-seams) | [`L1-019`](../../../../docs/specs/L1.md#l1-019-testability) | The backend defines `IAgentRunner`, `IMeshTransport`, `IRealtimeNotifier`, `IWorkspaceProvider`, `ISecretStore` and uses `TimeProvider`. Every automated test uses in-memory fakes for these, so tests never start an agent, open a real socket, or touch the user's credential store. An in-memory `SimulatedNetwork` connects many nodes in one process, with latency, loss, partitions and clock skew that can be configured. |

## Diagrams

### Isolate the Windows uninstall test

Both Windows suites record the shutdown request in the temporary test folder. The installer can exercise the normal uninstall path without reaching the installed worker.

![Simulated Windows tray shutdown](diagrams/sequence-windows-test.png)

### System context

In production the node uses the real outside world; in tests every one of those systems is replaced by a fake in the same process.

![System context — Test seams and the simulated network](diagrams/c4-context.png)

### Containers

Both test projects reference `Tutti.Testing`; acceptance tests host nodes through `TestNode`, which registers the fakes.

![Containers — Test seams and the simulated network](diagrams/c4-container.png)

### Components

`AddTuttiFakes` wires one fake per seam; transports for many nodes come from one `SimulatedNetwork`.

![Components — Test seams and the simulated network](diagrams/c4-component.png)

### Class structure

Each fake implements one seam; `SimulatedNetwork` owns its transports and decides delivery for each datagram.

![Class structure — Test seams and the simulated network](diagrams/class.png)

### Deliver across a partition and heal

Datagrams cross only between members of the same group while partitioned; after `Heal` every member receives multicasts again.

![Deliver across a partition and heal — Test seams and the simulated network](diagrams/sequence-partition.png)

### Block a real adapter in a test

Loading `Tutti.Testing` blocks the real world, so a real adapter that a test reaches by mistake throws instead of starting a process (L2-057 AC1).

![Block a real adapter in a test — Test seams and the simulated network](diagrams/sequence-guard.png)

## Measuring short deadlines (L2-057 AC8)

For measured waits of up to two seconds, use the settling rule from issue 084.
Keep the faster driver for setup and long simulations. Check the condition
on the calling task so a timeout leaves no polling task running.

```mermaid
flowchart LR
    A[Check task or condition] -->|Complete| B[Assert original node deadline]
    A -->|Pending| C[Allow up to 100 ms of real work]
    C -->|Complete| B
    C -->|Still pending within budget| D[Advance fake clock 20 ms]
    D --> A
    C -->|Budget exhausted| E[Fail with timeout]
```

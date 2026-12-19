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

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-057`](../../../../docs/specs/L2.md#l2-057-test-seams) | [`L1-019`](../../../../docs/specs/L1.md#l1-019-testability) | The backend defines `IAgentRunner`, `IMeshTransport`, `IRealtimeNotifier`, `IWorkspaceProvider`, `ISecretStore` and uses `TimeProvider`. Every automated test uses in-memory fakes for these, so tests never start an agent, open a real socket, or touch the user's credential store. An in-memory `SimulatedNetwork` connects many nodes in one process, with latency, loss, partitions and clock skew that can be configured. |

## Diagrams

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

# Service lifecycle

## Overview

Tutti runs in the background for each user, started by the operating system's service manager (slices 072-074). Two things must hold whoever starts it and however it is stopped. There is never more than one node per user, since two would share one database and one node ID. And a stop request must not strand work: the node hands its running jobs back to the factory before it goes.

- **instance lock** — `tutti.lock` in the per-user data folder, held for the life of the process
- **stop request** — `SIGTERM`, Ctrl+C or a service manager's stop; the host's `ApplicationStopping`
- **grace period** — how long a stop waits for running jobs to finish (`Tutti:Service:StopGrace`, default 30 s)

## Description

- **Single instance** (`InstanceLock`, `NodeApp.StartAsync`) — before the host starts anything, it opens `tutti.lock` with no sharing. .NET turns that into an exclusive `flock` on macOS and Linux and a share mode on Windows, so the operating system enforces it between processes and frees it when the process ends, even after a crash. If the lock is taken, the node logs "Tutti is already running for this user (it holds <path>), so this copy exits. Open the running one instead." It starts no listener, mesh or worker, and `RunAsync` returns 0, because nothing is wrong and the first node carries on (L2-041 AC3). The process ID is written into the file to help with support; nothing reads it.
- **Exit codes** (`NodeApp.RunAsync`) — 0 after a stop request and for a second instance; 1 when the port is in use (L2-042 AC3).
- **Graceful stop** (`NodeShutdown`) — a hosted service registered after all the others, so the host stops it first, while presence, replication and storage still run. In order:
  1. `JobWorker.Hold()` — claim nothing new. The hold is never released.
  2. `JobWorker.WaitForIdleAsync(StopGrace)` — runs that finish in time complete as usual, with their results.
  3. `JobWorker.StopAllAsync` — the agents still running are cancelled (SIGTERM, then the process tree is killed after 5 s, L2-030), and each run records `JobRequeued` with reason `node-stopping` and `ConsumesAttempt = false`. It is not the job's fault that its computer stopped.
  4. `LedgerReplicator.FlushAsync(2 s)` — the requeues reach the peers, so another computer can claim them at once. One that misses this is repaired by anti-entropy (L2-017), and the lease (L2-025) covers the rest.
  5. Then the host stops the other services: presence multicasts `Leave` (L2-009) and storage closes. `RunAsync` returns 0 (L2-041 AC2).
- **Host timeout** — `HostOptions.ShutdownTimeout` is the grace period plus 20 s, so the host never cuts the sequence short. If it fires anyway, the jobs are requeued at once.
- **A crash** — nothing above runs. The jobs stay `Running` on this node. Start-up recovery requeues them when the node is back (L2-026), and the lease monitor requeues them sooner if peers see the node go silent (L2-025).
- **Tests** — `TestNode` sets a grace of 0, so disposing a node stops it at once. `TestNode.KillAsync()` calls `NodeShutdown.Abandon()` before disposing, so the stop behaves like a crash, as the start-up recovery tests need.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-041`](../../../specs/L2.md#l2-041-background-service-lifecycle) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | AC2: when the grace period ends, the agent is stopped, the job requeued and the process exits with code 0. AC3: a second instance logs "Tutti is already running" and exits; the first continues. |

## Diagrams

### Class structure

The start-up path takes the lock; the shutdown service drives the worker and replication.

![Class structure — Service lifecycle](diagrams/class.png)

### A graceful stop

Stop claiming, wait out the grace period, requeue, publish, then leave.

![A graceful stop — Service lifecycle](diagrams/sequence-stop.png)

### A second instance starts

The operating system's file lock decides which copy runs.

![A second instance starts — Service lifecycle](diagrams/sequence-second-instance.png)

## Tests

- `backend/tests/Tutti.Acceptance/ServiceLifecycleTests.cs`:
  - AC2: a job is still running 29 s into a stop and is requeued (`node-stopping`, no attempt) after 30 s, and nothing new is claimed.
  - A job that finishes inside the grace period succeeds.
  - A stop request exits with 0.
  - AC3: a second real host on the same data folder exits with 0, logs the message and listens on no port, while the first keeps serving.

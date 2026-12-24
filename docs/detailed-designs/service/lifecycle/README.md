# Service lifecycle

## Overview

Tutti runs in the background for each user, started by the operating system's service manager (slices 072-074). Two things must hold whoever starts it and however it is stopped. There is never more than one node per user, since two would share one database and one node ID. And a stop request must not strand work: the node hands its running jobs back to the factory before it goes.

- **instance lock** — `tutti.lock` in the per-user data folder, held for the life of the process
- **stop request** — `SIGTERM`, Ctrl+C or a service manager's stop; the host's `ApplicationStopping`
- **grace period** — how long a stop waits for running jobs to finish (`Tutti:Service:StopGrace`, default 30 s)

## Description

- **Single instance** (`InstanceLock`, `NodeApp.StartAsync`) — before the host starts anything, it opens `tutti.lock` with no sharing. .NET turns that into an exclusive `flock` on macOS and Linux and a share mode on Windows, so the operating system enforces it between processes and frees it when the process ends, even after a crash. If the lock is taken, the node logs "Tutti is already running for this user (it holds <path>), so this copy exits. Open the running one instead." It starts no listener, mesh or worker, and `RunAsync` returns 0, because nothing is wrong and the first node carries on (L2-041 AC3). The process ID is written into the file to help with support; nothing reads it.
- **Exit codes** (`NodeApp.RunAsync`) — 0 after a stop request and for a second instance; 1 when the port is in use (L2-042 AC3).
- **Live updates** — Kestrel drains HTTP requests before the node's hosted services stop. A factory event stream can otherwise wait for the next change indefinitely. Job events and output can wait for the very job the worker must requeue. Each server-sent event handler uses a disposable cancellation source linked to the request and the host's `ApplicationStopping` signal. Job events also observe the client lease. When any signal fires the handler releases its subscription and any peer output feed. A shutdown does not signal that the job finished. A reader can reconnect after the restart.
- **Graceful stop** (`NodeShutdown`) — once the web server drains, the host stops this service while presence, replication and storage still run.
  1. `JobWorker.Hold()` — claim nothing new. The hold is never released.
  2. `JobWorker.WaitForIdleAsync(StopGrace)` — runs that finish in time complete as usual, with their results.
  3. `JobWorker.StopAllAsync` — the agents still running are cancelled (SIGTERM, then the process tree is killed after 5 s, L2-030), and each run records `JobRequeued` with reason `node-stopping` and `ConsumesAttempt = false`. It is not the job's fault that its computer stopped.
  4. `LedgerReplicator.FlushAsync(2 s)` — the requeues reach the peers, so another computer can claim them at once. One that misses this is repaired by anti-entropy (L2-017), and the lease (L2-025) covers the rest.
  5. Then the host stops the other services: presence multicasts `Leave` (L2-009) and storage closes. `RunAsync` returns 0 (L2-041 AC2).
- **Host timeout** — `HostOptions.ShutdownTimeout` is the grace period plus 20 s, so the host never cuts the sequence short. If it fires anyway, the jobs are requeued at once.
- **A crash** — nothing above runs. The jobs stay `Running` on this node. Start-up recovery requeues them when the node is back (L2-026), and the lease monitor requeues them sooner if peers see the node go silent (L2-025).
- **Tests** — `TestNode` sets a grace of 0, so disposing a node stops it at once. `TestNode.KillAsync()` calls `NodeShutdown.Abandon()` before disposing, so the stop behaves like a crash, as the start-up recovery tests need.

### Staying awake

`StayAwake` looks every 15 s at the running jobs and the workflows of this computer that still have work ([L2-280](../../../specs/L2.md#l2-280-staying-awake-while-work-remains)). It holds idle sleep through `ISleepBlocker` and publishes the `node` scope when the state changes. `GET /api/node` gives it as `awake`.

| System | Hold | Why nothing is left after a crash |
| --- | --- | --- |
| macOS | `caffeinate -i -w <pid>` | It exits with the node's process |
| Linux | `systemd-inhibit --what=idle … tail --pid=<pid>` | `tail` exits with the node's process, and the inhibitor ends with it |
| Windows | `SetThreadExecutionState` on a thread that stays alive | Windows drops a thread's request with the thread |

Nothing blocks a sleep the owner asks for, so Linux takes only an `idle` lock, not `sleep`. A Linux without logind refuses it. Settings then says the computer can't hold sleep.

A look that comes more than 75 s late means the computer slept. The gap goes into `sleep_gaps`, which the scores read. Each running job gets a `JobHeartbeat` with `sleptMs`, so every computer sees it, and older peers ignore the field.

![Hold sleep while work remains](diagrams/sequence-awake.png)

### An update waits for running jobs

A deploy used to give running jobs 30 s and then requeue them, which threw away hours of agent work. Now the installer builds first and drains the node before it swaps the files ([L2-279](../../../specs/L2.md#l2-279-updates-wait-for-running-jobs)).

The installer and the node talk through `<data>/update/`. It needs no session, works in Bash and PowerShell alike, and only the owner can write there.

| File | Written by | Meaning |
| --- | --- | --- |
| `node` | node | Its process ID. Without a live one the installer doesn't wait |
| `request` | installer | `drain <version>`, kept fresh, or `later <version> <time>` between tries. A `drain` older than a minute is ignored |
| `status` | node | `<version> <jobs left>` |
| `now` | node or `--force` | Stop waiting |

- `UpdateWatch` holds `JobWorker` while a request stands and shows it as `update` in `GET /api/node`. A held worker announces no free slots.
- `installer/drain.sh` serves macOS and Linux, and `Wait-TuttiJobs` in `lib.ps1` serves Windows. All three build into `<app>.new` first, so the old version runs until the swap.
- After the drain the installer reads `VERSION` again. Every commit changes it, so a newer commit is built before the one restart. Deploys queued behind it find their commit installed and end.
- An unanswered request (20 s) means a node that hangs, and it is restarted as before.

![An update waits for running jobs](diagrams/sequence-drain.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-041`](../../../specs/L2.md#l2-041-background-service-lifecycle) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | AC2: when the grace period ends, the agent is stopped, the job requeued and the process exits with code 0. AC3 covers the single instance lock. AC4 closes live updates before the worker finishes or requeues its jobs. |
| [L2-280](../../../specs/L2.md#l2-280-staying-awake-while-work-remains) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Idle sleep is held while there is work here, and a sleep that happened anyway is recorded. |
| [L2-279](../../../specs/L2.md#l2-279-updates-wait-for-running-jobs) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | An update takes no new jobs and waits for the running ones, up to a limit. |

## Diagrams

An owner or client can keep a live view open during a planned restart.

![C4 context for a service restart](diagrams/c4-context.png)

The operating system owns the process. The node owns both the streams and durable job state.

![C4 container view of the node](diagrams/c4-container.png)

The host lifetime signal releases all three kinds of streams before the worker shuts down.

![C4 component view of live updates and shutdown](diagrams/c4-component.png)

### Class structure

The start-up path takes the lock; the shutdown service drives the worker and replication.

![Class structure — Service lifecycle](diagrams/class.png)

### A graceful stop

Close live streams, stop claiming, wait out the grace period, requeue, publish and leave.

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

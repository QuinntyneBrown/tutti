# Run the agent with a local worker

## Overview

Queued jobs are only useful once something runs them. The job worker is the part of each node that takes queued jobs while it has free slots, prepares a workspace, starts the agent CLI with a standard preamble, records its output and turns its exit into a result. It must survive anything a single job does, so one bad job never stops the node from running the next. On its own, without a mesh, this is how a node runs the jobs submitted to it (isolated mode).

- **slot** — capacity for one concurrent job; the node settings' `slots`, 1-8, starting from `Tutti:Worker:Slots` (default 1); see [Node settings API and capabilities](../../scheduling/node-settings/README.md)
- **preamble** — text put before the user's prompt telling the agent its job ID, its workspace, that nobody is watching, and that it must end with a summary
- **result summary** — the last 4000 characters of the agent's output, or the failure reason

## Description

- **`JobWorker`** (`backend/src/Tutti.Node/Worker/JobWorker.cs`) — a background service. It wakes when the ledger reports a `Queued` job or a run ends, and otherwise every second. While fewer runs than slots are active and at least one agent is installed, it picks the best queued job (highest priority, then oldest `JobCreated` timestamp) for which it has an agent, claims it through the [claim protocol](../../scheduling/claim-protocol/README.md) (at once when no peer is online, otherwise after a 300 ms claim window) and starts the run in the background.
- **Start-up recovery** — before its first claim, the worker requeues or fails the runs an earlier process left `Running` here ([Recover interrupted jobs at start-up](../../lifecycle/startup-recovery/README.md)).
- **Heartbeats and superseded runs** — each run writes `JobHeartbeat` every 5 s, and stops without a result when the ledger hands it to the queue meanwhile ([Lease, heartbeat and requeue](../../lifecycle/lease/README.md)).
- **Agent choice** — a job that requires `agent:<name>` runs only with that profile; otherwise the first installed profile in saved priority order is used (Codex first by default). When `draft.ModelTier` is set (L2-312 AC3), `ProfileFor` skips installed profiles that have no model mapped for that tier, resolves the model via `settings.Apply(profile).ResolveModel(tier)`, passes it to `AgentArguments.Build` and `AgentArguments.Resume` while keeping built-in unrestricted launch flags (`--dangerously-skip-permissions` / `--yolo`) and custom argument templates untouched, and records `AgentRun.Model` for heartbeats, `JobCompleted`, and APID 16 telemetry. A node with no installed agent claims nothing, and jobs stay `Queued`.
- **A run** — prepares the workspace (slice 015; a failed checkout writes `JobCompleted(Failed, "Repository checkout failed: …")` and never starts the agent), writes `JobStarted`, builds the arguments from the profile with the preamble plus the prompt, and runs `IAgentRunner` with the run's optional timeout: the shorter of the job's `timeLimitSeconds` (L2-064) and the profile's configured timeout (L2-263), or `null` when neither is set so the agent runs without a timer. When a timeout applies, it is a duration handed to the runner when the agent starts, so time in the queue or spent preparing the workspace never counts; a run that reaches it fails with "Timed out after <N> s", N being the timeout that applied. Each output line is appended to the output log and to a 4000-character tail. Exit `0` gives `Succeeded` with the tail as summary; a non-zero exit gives `Failed` with the exit code and the tail; a timeout gives `Failed` with "Timed out after <N> s"; a start error gives `Failed` with the reason.
- **Failure isolation** — any exception in a run is logged with the job ID and recorded as `Failed` ("Unexpected error: …"); the loop itself catches and logs its own errors and keeps going (L2-030 AC4). On shutdown a running job is left `Running`; start-up recovery requeues it (slice 057).
- **`AgentRunner`** — the real `IAgentRunner`, which runs the agent through `IProcessRunner`, so the process tree is stopped on timeout (L2-030 AC3). What the agent left running is stopped when it exits; see [Leftover processes](../job-workspace/README.md#leftover-processes-and-locked-folders).
- **Windows browser checks** — `JobWorker.Preamble` adds guidance for the built-in Codex template on the executing Windows peer. The worker counts the guidance before choosing between an argument and standard input. Project browser tests remain available. If access is denied, Codex should stop launching browsers, use static checks where possible and report any required browser verification as blocked. Launching `chrome-headless-shell.exe` directly can reproduce the same failure. The [Windows tray](../../service/windows/README.md) applies the crash policy independently of these instructions.
- **`OutputLog`** — appends lines to `<data>/output/<jobId>.log`, capped at 10 MiB and kept 7 days, and streams them to subscribers through `GET /api/jobs/{id}/output`; see [Output log and local output stream](../../output/local-output/README.md). The worker calls `Begin` before a run and `End` after it.

### Hung agents

A heartbeat proves only that the node is alive. A hung agent used to keep its slot until someone looked ([L2-273](../../../specs/L2.md#l2-273-stop-and-restart-a-hung-agent)).

- `WatchAsync` runs beside the agent and compares `AgentRun.ActiveAt` with the limit every 10 s.
- `AgentRun.Doing` names the running tool and selects the longer limit.
- An agent that was asked for events but has printed nothing counts as one that reports them. It has hung before its first event.
- When two checks lie more than a minute apart, the computer slept. The count starts again.
- The run is stopped through its own token, so a cancel or shutdown that arrives first keeps its meaning.
- A model that writes one message for over 15 min without an event would be stopped. The owner can raise the limit.

![A hung agent is stopped](diagrams/sequence-stalled.png)

### Step command checks (L2-339)

Owners can attach up to 5 verification commands (`JobCheck`: `Name`, `Command`, `TimeoutSeconds`) to a repository-backed workflow step. Checks run with the rights of the Tutti service account — the same trust boundary as agents themselves — so:

- Only owner-authored workflows (`WorkflowCard.Checks`) may define checks. Public/client submissions, task lists and pause answers cannot add or modify checks (`JobDraftParser.Parse` rejects `checks`).
- `WorkflowParameters.Resolve` never substitutes `{{param}}` placeholders inside check commands.
- Opening/uploading a `.workflow.json` file displays all commands for review before saving or running.
- `StepChecks.RunAsync` runs each check in order inside the job checkout (`sh -c` on Unix, `cmd.exe /d /s /c` on Windows) after the agent exits 0 and **strictly before** `PushBranchAsync` / `VerifyImplementationAsync`.
- Output is passed through `Redactor` and bounded to `JobWorker.SummaryLength` like agent output.
- Any non-zero exit code, timeout or start error stops remaining checks and fails the attempt with `FailureCauses.Check` (`"check"`), naming the check. If attempts remain, the next attempt continues in the same checkout (L2-274) and its preamble includes the failed check name and end of output.

![Step command checks](diagrams/sequence-step-checks.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-030 AC6](../../../specs/L2.md#l2-030-run-the-agent) | [L1-008](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | The built-in Windows Codex preamble shall instruct the agent to stop retrying blocked browser launches and identify unverified checks. |
| [`L2-030`](../../../../docs/specs/L2.md#l2-030-run-the-agent) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | The node starts the agent with the resolved profile, using the job prompt plus a standard preamble. The preamble tells the agent its job ID, its workspace, and that it must end with a summary. Output (stdout and stderr) is recorded and also streamed to subscribers. The job succeeds when the agent exits with code 0 before any active timeout (off by default per profile, configurable 60-14,400 s via Settings or startup config, L2-263). A non-zero exit, a timeout or a failure to start makes the job fail. The result summary is the last 4000 characters of the output. When `pushBranch` is true and the workspace has new commits, the node pushes them to the branch `tutti/<jobId>`, and records the branch name and head commit in the result. |
| [`L2-263`](../../../../docs/specs/L2.md#l2-263-configurable-agent-run-timeout) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | Agent run timeouts are off by default (`null`); `JobWorker.TimeoutFor` passes `null` when neither the job nor the profile sets a timeout, and `ProcessRunner` omits the timer while preserving cancellation. |
| [`L2-064`](../../../../docs/specs/L2.md#l2-064-job-time-limit) | [`L1-021`](../../../../docs/specs/L1.md) | A draft can carry `timeLimitSeconds`, from 60 to 14,400. The computer that runs the job stops the agent's process tree once the agent has run for that long, or for its own profile timeout if that is shorter, and the job becomes `Failed` with "Timed out after <N> s". Time in the queue or preparing the workspace does not count. |
| [`L2-010`](../../../../docs/specs/L2.md#l2-010-network-interface-selection) | [`L1-003`](../../../../docs/specs/L1.md#l1-003-peer-discovery-and-presence) | The node joins the multicast group on every up, non-loopback, multicast-capable IPv4 interface, unless `Tutti:Mesh:Interface` names exactly one interface. Interfaces that are virtual (Docker, VPN tunnels) are excluded by default. |
| [L2-273](../../../specs/L2.md#l2-273-stop-and-restart-a-hung-agent) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | A run without activity is stopped and tried again. |
| [`L2-312`](../../../../docs/specs/L2.md#l2-312-select-a-model-tier-on-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | The worker selects the highest-priority installed provider configured for the job's `modelTier`, launches and resumes the agent with that tier's resolved model, and records `AgentRun.Model` on heartbeats, completion, and telemetry. |
| [`L2-339`](../../../../docs/specs/L2.md#l2-339-let-a-command-decide-whether-a-step-passed) | [`L1-026`](../../../../docs/specs/L1.md#l1-026-workflows) | Run up to 5 owner-defined commands after the agent succeeds and before pushing, failing with cause `check` on non-zero exit, timeout or start error and handing the tail to retries. |

## Diagrams

### System context

The node runs the agent CLI as the signed-in user, in the job's workspace.

![System context — Run the agent with a local worker](diagrams/c4-context.png)

### Containers

The worker writes job events to the ledger and output to files.

![Containers — Run the agent with a local worker](diagrams/c4-container.png)

### Components

The worker composes the agents, workspaces and ledger services.

![Components — Run the agent with a local worker](diagrams/c4-component.png)

### Class structure

The worker depends only on seams and services, so tests drive it with fakes.

![Class structure — Run the agent with a local worker](diagrams/class.png)

### Run a queued job

Each step is a durable ledger event; any exception ends in `Failed` and the loop continues.

![Run a queued job — Run the agent with a local worker](diagrams/sequence-run.png)

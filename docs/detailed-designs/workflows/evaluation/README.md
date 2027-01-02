# Evaluation and repair

[L2-351](../../../specs/L2.md#l2-351-evaluate-and-repair-every-run) · [Epic 510](../../../issues/510-universal-evaluation.md)

```mermaid
flowchart LR
 Owner --> Worker --> Evaluation --> Ledger
 Evaluation -->|gaps| Tickets --> Worker
 Ledger --> Workflow --> Evaluation
```

## Destinations
The worker starts in its checkout. An owner can name any authorized destination directly. Named folders remain placement hints and environment bindings. Resolve the requested path without walking its contents. Explicit read-only bindings still receive independent copies. Client jobs retain their existing access boundary. Worker slots govern concurrency.

## Job protocol

```mermaid
sequenceDiagram
    Worker->>Agent: Goal, criteria and latest tickets
    Agent-->>Worker: Output and artifacts
    Worker->>Worker: Schema, review and configured checks
    Worker->>Evaluator: Fresh session with candidate evidence
    Evaluator-->>Worker: One finding per criterion
    alt unresolved
        Worker->>Ledger: JobRequeued with findings and checkpoint
    else accepted
        Worker->>Ledger: JobCompleted with evidence after publication
    end
```

The immutable draft supplies the goal and optional evaluation strings. Stable indexes identify tickets within one job. Every execution error opens an execution ticket. A fresh evaluator writes JSON outside the checkout. Reject missing, duplicate or unreasoned decisions. A repair iteration sees the original goal, redacted gap evidence, prior descopes and publication history. Keep the latest findings on the read model and every iteration in event history. Retry delays saturate while work continues. Explicit cancellation stops the loop. Replay old completion records unchanged.

## A gap that repeats

Each evaluator starts fresh, so on its own it can't see that it asks for the same repair as the last ones ([L2-356](../../../specs/L2.md#l2-356-recognise-a-gap-that-repeats)).

- `Evaluation.OpenRounds` counts, for each criterion, how many evaluations in a row left it open. It reads the `JobRequeued` events, which an unfinished job always keeps. No event or field was added, because older computers refuse unknown ones.
- From `Evaluation.Repeats` (3) on, `JobWorker` adds the count to the agent's preamble and to the evaluator's instructions.
- The evaluator may then descope what only somebody else can do, with the reasons that L2-351 AC4 asks for. It is told never to descope work that the job can still improve.
- There is no limit on repairs. The count only informs.

## When the evaluator fails

The agent's work is done by then, so `JobWorker` keeps it and evaluates it again ([L2-355](../../../specs/L2.md#l2-355-recover-from-an-evaluator-that-hangs-or-fails)).

- `EvaluateAsync` runs the evaluator under `WatchAsync`, the stall watcher of the agent's own run, with the same limits. Run timeouts are off by default, so without it a hung evaluator would hold the job and its slot for good. An agent that doesn't report events is never stopped for silence (L2-273 AC3).
- The evaluator's events are read only for activity and its last words. They don't change the session, turns or cost shown for the job.
- Each evaluation writes to a new file, so a decision that an earlier one left behind is never read.
- After a stall, a crash or an unusable decision, the next evaluator is told the reason. After `MaxEvaluations` (3) the job is requeued with cause `evaluation`.
- A usage limit or a missing sign-in suspends the agent and hands the job back, as in the agent's own run. The agent then goes on in the same checkout.

## Workflow evaluation

```mermaid
flowchart LR
  Steps --> Findings
  Tasks --> Findings
  Nested --> Findings
  Findings --> Aggregate
  Aggregate -->|custom criteria| Integration
  Integration -->|gap| Repair --> Integration
  Integration -->|verified| Done
  Aggregate -->|all criteria met| Done
```

A workflow's default evaluation is the conjunction of its step outcomes, nested runs and task batches. Custom cross-step criteria add a final integration job downstream of the leaves. That job uses the same worker protocol. Validate generated task graphs before completion so that an invalid graph can be repaired under its original job ID. Keep the legacy status for scheduling and protocol compatibility alongside lifecycle in owner and client projections.

## Progress

Desktop and tablet show Working until completion and Done thereafter. Present per-step evidence in native disclosure controls, expanded for tickets and descopes. Keep the legacy scheduler state for command availability and historical diagnostics. Show withdrawn scope separately. The board and reports reuse the lifecycle labels.

## Folder recovery

Prefer the eligible node advertising all requested aliases. If none advertises them, the worker with the required non-folder capabilities records a missing-input ticket. On repair it supplies every available binding and describes missing aliases without exposing their private paths. The announcement budget applies only to broadcast names. Existing owner placement and client rules still apply.

## Repeated blockers

A reported blocker opens an execution ticket. After repair, the evaluator receives the candidate and the reported limitation. An unsupported pass leaves the ticket open. A reasoned descope closes only that scope. Structured output contracts remain valid for downstream consumers. A fully descoped generator releases no generated tasks. Job submission responses carry the same lifecycle as reads.

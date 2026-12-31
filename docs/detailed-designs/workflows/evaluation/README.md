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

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

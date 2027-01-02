# Workflow attempt recovery

L2-347 and L2-348 extend the existing worker and ledger. Every peer folds the same attempt events. The worker records bounded waits, saves collected files by immutable ID, and exposes hash-checked copies as retry inputs. Only a successful final result supplies dependent jobs. When retries run out, the failed job remains in history. Its dependents stay blocked. Resume run replaces affected steps while preserving completed siblings and prior-attempt inputs. Explicit cancellation remains terminal.

```mermaid
sequenceDiagram
  Worker->>Ledger: Record failed attempt and checkpoint
  Ledger->>IssueStore: Report once per job
  IssueStore->>Ledger: Reconcile missed attempts
  alt attempts remain
    Ledger->>Worker: Retry after deadline
  else exhausted
    Owner->>Ledger: Resume failed branch
  end
  Worker->>Ledger: Publish successful result
  Ledger->>Worker: Release ready dependents
```

IssueStore writes a redacted entry to issue_outbox. Private and shared failed attempts both reach local reporting. Only shared ledger events enter mesh replication. The outbox retries delivery independently, groups reports by cause and step, and reopens recurring failures.

## L2-350 — Continue useful work

[ADR-0004](../../../adr/general/0004-continue-recoverable-work.md) applies at the worker launch in the sequence above. The standard preamble asks for authorized repairs and parallel progress. Before launch the worker prefers the current failed attempt, then the directly linked retry source in the local ledger. Include the whole recorded summary, redacted and at most 4,000 characters long, the cause, recorded file names and commit as untrusted JSON. Omit missing history. A listed file or checkout commit needs verification before reuse or publication claims. The input staging service remains authoritative for available files.

A reported failure, an evaluator's gaps or a workflow answer over 4,000 characters is recorded by `JobOutputReader.Bound` with its start, a `[…]` mark and its end ([L2-358](../../../specs/L2.md#l2-358-pass-on-the-end-of-a-failure)). The remedy usually stands at the end. Instructions that become too long for a command line because of this go into a file ([L2-357](../../../specs/L2.md#l2-357-start-an-agent-with-long-instructions)).

Template review uses the existing masked failure summaries and field allowlist to propose targeted prompt changes. The bundled workflow keeps its checkpoint policy and graph. Update owner templates through revision-checked saves, compare the resulting definitions and retain the previous revision for rollback. No schema, UI, state transition or permission changes.

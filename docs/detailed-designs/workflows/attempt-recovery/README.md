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

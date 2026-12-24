# Owner checks

## Overview

A computer can see the factory yet be unable to run a particular job. These checks separate connectivity, permission and execution evidence. Only the local owner may request repairs.

## Description

**WorkflowPage**. Evaluate draft cards against the current snapshot without recording ledger events. Preserve dependency edges, count slots once and mark repository permissions unknown until checked.

**DiagnosticsPage**. Use an owner-only view at `/diagnostics` (reached directly, from job detail, or from workflow readiness checks). Show time, next action and a fresh check after an explicit repair. The owner may copy instructions for a peer but cannot alter its consent.

**DiagnosticsPage**. Bind one fixed offline check per selected identity to a node capability. Reuse the normal claim, cancellation and job detail routes. Verify executor and attempt evidence before displaying success.

### Diagnostics navigation

The application shell treats `/diagnostics` and `/diagnostics?jobId=…` as standalone pages. The page layout supplies the only banner, including the Jobs link, factory identity and theme control. The shell leaves document scrolling enabled so verification results stay reachable on desktop. Navigating back to `/jobs` restores the factory toolbar and its fixed desktop panels.

### Returning workers

Use the existing paused and ready status rows. A visible diagnostics page reads the owner snapshot every five seconds. Skip overlapping requests, discard a read overtaken by a manual check and stop on destruction. Keep failed readings visibly stale until a successful read. Keep the selected identity set intact when a computer disappears. Block submission until it returns or the owner explicitly removes unavailable selections. A direct-only path adds a separate explanation to the local action. A pause ends only when a new snapshot confirms the owner has resumed that worker. Existing queued jobs use the normal scheduler.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-108 | L1-029 | Show which steps can run on which computers before starting a workflow. |
| L2-109 | L1-029 | Provide a troubleshooting view at `/diagnostics` (linked from job detail and workflow readiness checks) with an explanation, next action and verification result. |
| L2-111 | L1-029 | Run a small owner-initiated software check that proves each selected computer actually completed a job with the required agent. |

## Diagrams

The owner checks the factory from one computer.

![The owner checks the factory from one computer.](diagrams/context.png)

The local node owns the durable job record.

![The local node owns the durable job record.](diagrams/container.png)

The report reads live evidence.

![The report reads live evidence.](diagrams/component.png)

The view depends on a snapshot provider.

![The view depends on a snapshot provider.](diagrams/classes.png)

Show which steps can run on which computers before starting a workflow.

![WorkflowPage and FactoryDiagnostics](diagrams/195.png)

Provide a troubleshooting view from Computers and job detail with an explanation, next action and verification result.

![DiagnosticsPage and FactoryDiagnostics](diagrams/196.png)

Run a small owner-initiated software check that proves each selected computer actually completed a job with the required agent.

![DiagnosticsPage and JobWorker](diagrams/198.png)

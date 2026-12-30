# File Tutti issues

## Overview

A worker is the node that runs a job. Its ledger records the final outcome after retries. The owner can review a failure report or submit a separate report from the local session.

## Description

IssueStore listens for LedgerStore.JobChanged after commit. It matches the worker ID against CurrentNode and requires Failed. A job ID identifies a failure across repeated notifications. Redactor removes known credentials before storage. Storage errors are logged separately so a report cannot change the job result.

IssueEndpoints uses RequireOwner and the local session CSRF check. POST /api/issues accepts JSON with title (1–160 characters on one line) and description (1–4096 characters), trims both, and returns 201 with a Location for retrieval. GET /api/issues lists reports. Invalid reports return 400, bodies over 32 KiB return 413 and unavailable storage returns 503.

Numbered Markdown files live under the node data directory in issues. Set Tutti__Issues__Directory to an absolute docs/issues path to share a checkout with the Issues Viewer. The writer serializes number allocation, scans existing numbers and publishes a temporary file by rename. A failure filename includes the job ID. Only generated report names are exposed over HTTP. A report remains until the owner removes it, including after clearing job history.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| L2-334 | L1-017 | Tutti shall file one issue for each job a worker finishes as Failed and accept owner reports through the local API. |

## Diagrams

The owner files and reviews reports locally.

![Context](diagrams/context.png)

The node owns persistence.

![Containers](diagrams/container.png)

Manual and automatic filing share one store.

![Components](diagrams/component.png)

The store receives committed job states.

![Classes](diagrams/classes.png)

A worker reports a terminal failure once.

![Failure](diagrams/failure.png)

The owner can also file a report directly.

![Submission](diagrams/submission.png)

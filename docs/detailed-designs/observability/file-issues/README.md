# File Tutti issues

## Overview

A worker is the node that runs a job. Its ledger records the final outcome after retries. The owner can review a failure report or submit a separate report from the local session.

## Description

IssueStore listens for LedgerStore.JobChanged after commit. It matches the worker ID against CurrentNode and requires Failed. A job ID identifies a failure across repeated notifications. Redactor removes known credentials before storage. Storage errors are logged separately so a report cannot change the job result.

IssueEndpoints uses RequireOwner and the local session CSRF check. POST /api/issues accepts JSON with title (1–160 characters on one line) and description (1–4096 characters), trims both, and returns 201 with a Location for retrieval. GET /api/issues lists reports. Invalid reports return 400, bodies over 32 KiB return 413 and unavailable storage returns 503.

### Test isolation (L2-345 AC6)

The installed service exports its issue directory. AgentRunner removes both issue settings when preparing a child process, leaving the service environment unchanged. TestNode independently sets its own issues path and disables automatic publication before applying explicit fixture settings. Restarting with the same data path preserves the outbox. Only publication fixtures enable publication against a temporary Git remote. No failure text or job title is filtered.

Numbered Markdown files live under the node data directory in issues. Set Tutti__Issues__Directory to an absolute docs/issues path to share a checkout with the Issues Viewer. Source installers (`installer/macos/` and `installer/linux/`) set `Tutti__Issues__Directory` automatically when installing from a Git checkout containing `docs/issues`. The writer serializes number allocation, scans existing numbers and publishes a temporary file by rename. A failure filename includes the job ID. Only generated report names are exposed over HTTP. A report remains until the owner removes it, including after clearing job history.

When the issues directory lies inside a Git checkout and `Tutti:Issues:AutoPublish` is not `false`, `IssueStore` enqueues newly created reports on a background channel consumed by `IssuePublisher`. `IssuePublisher` fetches `origin/main`, creates a detached temporary worktree under `<data>/issues-publish/<guid>`, checks for an existing `*-job-<id>.md` on `origin/main`, renumbers if `origin/main` already has a higher or equal number, commits only that single file with `--no-verify` (`NNN: <title>`) to avoid bumping `VERSION` or triggering a post-commit redeploy loop, and pushes `HEAD:refs/heads/main`. Non-fast-forward push races retry up to 3 times. Worktrees are always removed in `finally`. If a report was renumbered to match `origin/main`, `IssueStore` atomically renames the local file under its writer lock. Git or network failures are logged and leave both the local report and the recorded job outcome intact.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| L2-334 | L1-017 | Tutti shall file one issue for each job a worker finishes as Failed and accept owner reports through the local API. |
| L2-345 | L1-017 | Tutti shall automatically commit and push newly filed issues inside a Git checkout to `origin/main` using an isolated temporary worktree with `--no-verify`. |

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

When the issues directory is inside a Git checkout, newly created reports are published to `origin/main` from an isolated temporary worktree.

![Publish](diagrams/publish.png)

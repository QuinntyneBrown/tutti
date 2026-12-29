## Overview

The watcher keeps a source installation current during a signed-in session. The remote tip is the latest commit on the main branch at origin. Its code runs with the account’s permissions, so the owner must trust that remote and its publishers.

## Description

The source installer schedules a one-shot CLI command through launchd, a systemd user timer or Windows Task Scheduler. A separate process survives node restarts. SourceUpdate checks the branch and working tree, fetches main without prompts and merges the fetched commit by fast-forward only. It suppresses the usual background deployment hook during this merge.

The last successful commit lives in Git metadata. When it matches HEAD and the fetched tip, report the commit and skip. An explicit --force bypasses only that comparison. The lock, clean main requirement and ancestry check still apply. Failed checks leave it unchanged for the next tick. The Mac uses scripts/deploy-local with its existing lock and version check. Linux and Windows use their source installers. Force skips the wait for jobs after building. The node requeues interrupted jobs during shutdown or recovery.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-320 | L1-013 | A source installation in ~/projects/tutti (C:\projects\tutti on Windows) shall check origin/main every minute in the user session and force a local rebuild and restart when the tip changes. |

## Diagrams

The owner chooses the trusted checkout.

![Context view](diagrams/c4-context.png)

The scheduler runs independently of the node.

![Container view](diagrams/c4-container.png)

The check delegates source control and deployment.

![Component view](diagrams/c4-component.png)

Each process reports its exit code.

![class view](diagrams/class.png)

Only a successful install advances the marker.

![sequence view](diagrams/sequence.png)

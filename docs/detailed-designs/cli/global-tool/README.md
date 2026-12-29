## Overview

The .NET global tool gives each account a tutti command outside the checkout. The source watcher checks for updates once a minute. Between checks its process exits, so the operating system scheduler holds the evidence of a successful run.

## Description

Mac and Windows installers pack Tutti.Cli at the repository version and use the local package directory as the only tool source. The scheduler keeps using its separate copy during an upgrade. The Mac command link resolves to the global tool. Windows uses the account’s .NET tools directory.

TuttiCli dispatches update-status before token handling. WatcherStatus reads the launchd job in the Mac GUI session or the current Windows task and its last result through PowerShell. A running check or successful idle schedule returns zero. Failed or unavailable checks return nonzero. The command leaves the checkout and the node alone.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-321 | L1-024 | Source installers on macOS and Windows shall install and update tutti as a .NET global tool on PATH. The command tutti update-status shall report the local watcher state without changing it. |

## Diagrams

The owner checks the session scheduler.

![Context view](diagrams/c4-context.png)

The global tool reads the schedule independently.

![Container view](diagrams/c4-container.png)

The status command bypasses job submission.

![Component view](diagrams/c4-component.png)

The dispatcher forwards the exit code.

![class view](diagrams/class.png)

Inspection does not start a deployment.

![sequence view](diagrams/sequence.png)

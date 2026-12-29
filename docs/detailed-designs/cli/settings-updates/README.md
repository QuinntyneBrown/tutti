## Overview

About separates scheduler health from the running build’s version. An owner can prepare a manual deployment even when the scheduler fails.

## Description

On drawer creation the local session requests GET `/api/node/update/status`. The node runs update-status using the self-contained CLI beside the node, independent of login shell runtime settings, and a bounded noninteractive fetch of origin/main in the canonical checkout. The fetch updates only the tracking ref. A numeric comparison of VERSION there with HealthReport.Version avoids treating a pending local deployment as installed. A failed fetch yields unknown even with cached refs. Only known scheduler summaries reach the browser.

POST `/api/node/update/terminal` requires the owner session and CSRF token. HostTerminal writes a separate fixed script that selects the checkout and queues tutti update-check without a newline. Enter invokes the existing locked fast-forward and deployment path. On failure the drawer gives manual instructions. The separate Update now action still controls a waiting deployment.

Desktop and tablet headers expose a native reload beside Full screen. A reload retains the URL. Browser full screen may end and unsaved input may be lost. Dialogs keep focus until closed.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-322 | L1-013, L1-024 | Settings shall show source update status and prepare an owner-confirmed local upgrade. |
| L2-323 | L1-031, L1-033 | People shall be able to reload the current page from desktop and tablet mode without browser controls. |

## Diagrams

![c4-context view](diagrams/c4-context.png)

![c4-container view](diagrams/c4-container.png)

![c4-component view](diagrams/c4-component.png)

![class view](diagrams/class.png)

![status view](diagrams/status.png)

![launch view](diagrams/launch.png)

![refresh view](diagrams/refresh.png)

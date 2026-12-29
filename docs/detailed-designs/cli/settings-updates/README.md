## Overview

About separates scheduler health from the running build’s version. An owner can prepare a manual deployment even when the scheduler fails.

## Description

On drawer creation the local session requests GET `/api/node/update/status`. The node runs update-status using the self-contained CLI beside the node, independent of login shell runtime settings, and a bounded noninteractive fetch of origin/main in the canonical checkout. The CLI uses an ASCII hyphen after Version watcher so redirected Windows streams preserve the separator. Accept the legacy em dash too and return only known watcher labels. The fetch updates only the tracking ref. A numeric comparison of VERSION there with HealthReport.Version avoids treating a pending local deployment as installed. A failed fetch yields unknown even with cached refs. Only known scheduler summaries reach the browser.

POST `/api/node/update/terminal` requires the owner session and CSRF token. HostTerminal writes a separate fixed script that selects the checkout and queues tutti update-check without a newline. Enter invokes the existing locked fast-forward and deployment path. On failure the drawer gives manual instructions. The separate Update now action still controls a waiting deployment.

The header requests an in-place refresh. One operation fetches the current shell without caching and checks the device role. Only same-origin application entry and stylesheet URLs are eligible. The entry module exposes a mount function. Importing a new build while the current app is mounted leaves the old instance active until the module and stylesheet are ready. A failed download leaves the old controls available with a warning toast.

Angular destroys the old application and its subscriptions, then starts the selected build on the same URL. The original document retains its CSP nonce and full-screen element throughout. Unchanged builds reuse the loaded module and refresh stores on startup. Unsaved input may reset. Dialogs keep focus until closed.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-322 | L1-013, L1-024 | Settings shall show source update status and prepare an owner-confirmed local upgrade. |
| L2-323 | L1-031, L1-033 | People shall be able to hot reload the deployed UI at the current desktop or tablet URL without leaving full screen. |

## Diagrams

![c4-context view](diagrams/c4-context.png)

![c4-container view](diagrams/c4-container.png)

![c4-component view](diagrams/c4-component.png)

![class view](diagrams/class.png)

![status view](diagrams/status.png)

![launch view](diagrams/launch.png)

![refresh view](diagrams/refresh.png)

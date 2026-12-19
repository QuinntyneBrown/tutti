# Local web host

## Overview

Each Tutti node serves its own web UI and local API to the person signed in on that computer. The local web host is the part of the node that accepts those HTTP requests. It listens only on the loopback interface, so nothing on the LAN can reach the API, and it serves the Angular build with a fallback that lets the browser handle client-side routes such as deep links to a job.

- **loopback** — the `127.0.0.1` and `[::1]` addresses, reachable only from the same computer
- **app shell** — the Angular build's `index.html`, which boots the single-page application
- **web root** — the folder that holds the Angular build; `Tutti:Web:Root`, or the content root's `wwwroot` by default
- **SPA fallback** — the rule that answers any non-API, non-file path with the app shell so the Angular router can resolve it

## Description

- **`WebHostOptions`** (`backend/src/Tutti.Node/Hosting/WebHostOptions.cs`) — the `Tutti:Web` settings: `Port` (default `7700`) and `Root` (web root override).
- **`NodeApp.Build(args, configure)`** (`backend/src/Tutti.Node/Hosting/NodeApp.cs`) — builds the `WebApplication`. It binds Kestrel with `ListenLocalhost(port)`, which listens on `127.0.0.1` and `[::1]` only. It serves the web root through `UseDefaultFiles` and `UseStaticFiles`, maps the `/api` route group, answers unknown `/api/*` paths with `404`, and maps `MapFallbackToFile("index.html")` for every other path. It logs a warning when the web root has no `index.html`. The optional `configure` callback lets tests add services or loggers before the build.
- **`NodeApp.TryStartAsync(app)`** — starts the host. When the port is already bound it catches the `AddressInUseException`, logs a critical message that names the port and the `Tutti:Web:Port` setting, and returns `false`. On success it logs `Tutti is running at http://localhost:<port>/`.
- **`NodeApp.RunAsync(app)`** — the entry point used by `Program`: returns exit code `1` when start-up fails, otherwise waits for shutdown and returns `0`.
- **Angular build output** — `frontend/angular.json` writes the `tutti-web` application's production build straight into `backend/src/Tutti.Node/wwwroot` (ignored by Git), so `npm run build` in `frontend` followed by `dotnet run --project backend/src/Tutti.Node` serves the current UI. Packaging the build into installers belongs to the service slices (072–074).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-042`](../../../../docs/specs/L2.md#l2-042-local-web-host) | [`L1-013`](../../../../docs/specs/L1.md#l1-013-node-runtime-and-hosting) | The node serves the Angular build and `/api/*` from Kestrel on `127.0.0.1` and `[::1]` only, on the port set by `Tutti:Web:Port` (default 7700). It shows its URL in its tray or menu-bar entry and in its logs. The tray and menu-bar entry follows in the installer slices. |

## Diagrams

### System context

The node owner's browser reaches the node through loopback only; other computers on the LAN cannot connect to the web host.

![System context — Local web host](diagrams/c4-context.png)

### Containers

Kestrel inside `Tutti.Node` serves both the static Angular build from the web root and the `/api` endpoints.

![Containers — Local web host](diagrams/c4-container.png)

### Components

The request pipeline tries static files first, then the API routes, then the API 404 fallback, and finally the SPA fallback.

![Components — Local web host](diagrams/c4-component.png)

### Class structure

`NodeApp` builds and starts the host from `WebHostOptions`; `Program` only calls `Build` and `RunAsync`.

![Class structure — Local web host](diagrams/class.png)

### Open a deep link

A deep link that is not a file and not an API route returns the app shell; the Angular router then shows the requested view.

![Open a deep link — Local web host](diagrams/sequence-deep-link.png)

### Start with the port in use

When another program holds the port, start-up stops with a critical message that names the setting to change, and the process exits with code 1.

![Start with the port in use — Local web host](diagrams/sequence-port-in-use.png)

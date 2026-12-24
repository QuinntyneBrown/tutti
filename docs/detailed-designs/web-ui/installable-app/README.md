# Installable app

## Overview

A progressive web app (PWA) is a web site that a browser can install, so that it opens in its own window and appears among the computer's applications. This feature makes the Tutti web UI installable at `https://tutti.local` and on `localhost`, offers **Install Tutti** in Settings, and shows a plain offline page when Tutti on this computer cannot be reached.

Two files make a site installable. The *web app manifest* names the app and its icons. The *service worker* is a script that the browser keeps and runs between the page and the network. A service worker can also keep copies of responses; this one deliberately keeps none. Tutti's pages carry a per-response Content-Security-Policy (CSP) nonce and job data is private, so a stored copy would be either wrong or unsafe.

Devices on the home network cannot open the app (L2-076), so installation applies to the computer that runs the node.

Status: built (issue 289). Real installation in Edge or Chrome is still to be checked by hand.

## Description

**Public files** (`frontend/projects/tutti/public/`), copied unchanged by the existing asset configuration:

- `manifest.webmanifest`: `name` and `short_name` `Tutti`; `id`, `start_url` and `scope` `/`; `display` `standalone`; `theme_color` and `background_color` `#0e0d12`, the dark canvas token, since dark is the default.
- `icons/icon-192.png`, `icons/icon-512.png` and `icons/icon-maskable-512.png`, drawn from the existing mark in `favicon.svg`. The maskable icon fills the square and keeps the mark inside the central 80%.
- `sw.js`: plain JavaScript with no build step and no imports.

**`index.html`** gains the manifest link and two `theme-color` metas, one per `prefers-color-scheme`. `ThemeService` sets both to the chosen theme's canvas colour once the owner has chosen a theme.

**Service worker.** `install` calls `skipWaiting()` and `activate` calls `clients.claim()`, so a changed worker takes over at once. The `fetch` handler returns without calling `respondWith` unless the request is a `GET` navigation, same-origin, and its path is neither `/api` nor below `/api/`. Event streams and `fetch` calls are not navigations, and downloads live under `/api`, so all of them bypass the worker. For a handled request the worker returns `fetch(event.request)` as is. If that rejects, or answers `502`, `503` or `504` (the gateway answers `502` after holding a page load for 60 s while the node restarts), the worker builds the offline page. The worker never opens `caches` or IndexedDB.

The offline page is a string inside `sw.js`, so it changes whenever the worker does and needs no request. Its response carries `Cache-Control: no-store` and `Content-Security-Policy: default-src 'none'; style-src 'nonce-N'; script-src 'nonce-N'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`, with `N` new for each response. The one script sets `data-theme` from the `tutti-theme` key that `ThemeService` writes. **Try again** is a link with an empty `href`. The node's own CSP is unchanged: `default-src 'self'` already permits the manifest and the worker.

**Node.** `UseStaticFiles` in `NodeApp` gains an `OnPrepareResponse` that sets `Cache-Control: no-cache` on `/sw.js` and `/manifest.webmanifest`. The built-in content type map gives `application/manifest+json` and `text/javascript`, which the acceptance test checks. The gateway forwards headers unchanged, and `HomeNetworkGuard` already refuses these files to home network devices.

**Registration.** `registerServiceWorker` runs after the app is stable, only when `serviceWorker` exists and `isSecureContext` is true: `register('/sw.js', { scope: '/', updateViaCache: 'none' })`. A rejection is ignored.

**Install offer.** `InstallStore` (`core/install-app.ts`) is created by an app initializer so that it is listening before the browser fires `beforeinstallprompt`. It keeps the event, exposes `offered` and `busy`, and clears the offer after the person answers, on `appinstalled`, and whenever the display mode is not `browser`. `InstallApp` (`frontend/projects/components/src/lib/install-app/`, separate `.ts`, `.html` and `.scss`, class `install-app`) draws the help line and button. `SettingsDrawer` gains an **About** block beside the version and shows `tutti-install-app` when `offered()`.

**Redeploys.** Nothing is cached, so the shell (`no-store`) and hashed chunks come from the node. `StaleBuildReload` (issue 089) still covers a tab that asks for a removed chunk.

**Testing.** The Playwright configuration sets `serviceWorkers: 'block'` for the existing stubbed tests, because a worker would sit between a page and its route stubs. PWA tests (`e2e/pwa.spec.ts`) allow it and run against a node that is built and published as the installers do it, on a free port with its own data folder, no mesh interface and telemetry off; they stop that node to reach the offline page. Automation cannot open the browser's install prompt, so tests dispatch a synthetic `beforeinstallprompt`. Real installation in Edge or Chrome at `https://tutti.local` is checked by hand.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|-------|--------------|-------------|
| `L2-266` | `L1-031` | The node's UI shall be an installable progressive web app (PWA). It shall offer **Install Tutti** in Settings, under About, only while the browser offers installation. Its service worker shall only answer a page load that cannot reach the node; it shall keep no copy of anything the node sends. |

## Diagrams

The context view shows that the browser, not Tutti, decides when installation is offered.

![C4 context view of the installable app](diagrams/c4-context.png)

The container view places the service worker between page loads and the gateway.

![C4 container view of the installable app](diagrams/c4-container.png)

The component view lists the new public files and the parts that offer installation.

![C4 component view of the installable app](diagrams/c4-component.png)

The class view shows that the install store holds at most one deferred prompt.

![Class structure of the installable app](diagrams/class.png)

A page load is passed through unchanged, or answered with the offline page; other requests never reach the worker's response.

![Loading a page online and unreachable](diagrams/load-and-offline.png)

The install sequence uses the browser's event once and then drops it.

![Installing Tutti](diagrams/install.png)

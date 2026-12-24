# 289 — Install Tutti as an app and use it full screen

**Status:** Completed · **Type:** Slice · **Journey:** J27 · **Effort:** 4 days

## Goal

People can install Tutti on their computer as an app, and on desktop enter and leave full screen from any page. When Tutti on this computer cannot be reached, the app says so plainly.

## Requirements

- [L2-266](../specs/L2.md#l2-266-installable-progressive-web-app) — Installable progressive web app
- [L2-267](../specs/L2.md#l2-267-full-screen-on-desktop) — Full screen on desktop
- [L1-031](../specs/L1.md#l1-031-installable-app-and-full-screen) — Installable app and full screen

## Design

- Magic Patterns, Tutti App: [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) (controls `fullScreen`, `install`, and `toast` `full-screen-refused`; Settings drawer, About), [Offline](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=jejoH4K1KtKsSCGG1wgbFv), [Welcome](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=xjQMd3mssuSXWvXk3n6HDh), [Job detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V), [Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB) and the [whole design](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=jZ2Uged67cfRi82E3uhKt7)

- HTML mocks: [full screen on](../mocks/pages/factory/full-screen.html), [full screen not available](../mocks/pages/factory/full-screen-unavailable.html), [full screen refused](../mocks/notifications/full-screen-toast/warning.html), [Install Tutti](../mocks/dialogs/node-settings/install.html), [installing](../mocks/dialogs/node-settings/install-busy.html), [offline](../mocks/pages/offline/default.html). The header button is in every page mock.
- Design system: [full screen toggle](../design-system/components/full-screen-toggle.html), [install app](../design-system/components/install-app.html), [offline page](../design-system/components/offline-page.html)
- Detailed designs: [installable app](../detailed-designs/web-ui/installable-app/README.md), [full screen](../detailed-designs/web-ui/full-screen/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Owner request: "Tutti shall be an installable PWA, and on desktop there shall be an option to be full screen."

Decisions:
- **Where the options are.** **Full screen** is an icon button beside the theme toggle in all three app headers, so it is visible on every page. **Install Tutti** is a one-off, so it sits in Settings under **About**, not in the header. It is therefore not offered on Welcome, before this computer is in a factory.
- **Name and state.** The button keeps one name, `Full screen`, and reports its state with `aria-pressed`.
- **Desktop** means a fine pointer that can hover, not a window width, so a narrow desktop window keeps the button and a phone or tablet never shows it.
- **The service worker stores nothing.** It only replaces a page load that cannot reach the node with an offline page built into `sw.js`. There is no cache to go stale or to hold private data.
- **Phones.** Devices on the home network cannot open the app (L2-076), so installing applies to this computer at `https://tutti.local` or `localhost`. Phone-width mocks cover narrow windows.

Intended differences between the mocks and Magic Patterns: the Magic Patterns screens hide the button below 640 px, since a mock-up cannot test the pointer; the mocks and the specification hide it by pointer type. The Magic Patterns Clients, Network, job and workflow screens show the button off and have no control for it.

Verification of steps 1 to 6: the Magic Patterns check type-checked cleanly; mocks 37 screens, 357 files, 0 errors and 0 warnings; design system 129 pages, 0 errors; contrast 79 passed in each theme; 11 diagrams rendered. Header, drawer, toast and offline mocks were looked at in light and dark at 1280 px and at 360 px with a touch pointer.

## Progress

Installable app ([L2-266](../specs/L2.md#l2-266-installable-progressive-web-app)) is built. Full screen ([L2-267](../specs/L2.md#l2-267-full-screen-on-desktop)) is built: `FullScreenService` and `tutti-full-screen-toggle` in the component library, placed before the theme toggle in `TopBar`, `PageLayout` and `SettingsLayout`. Acceptance tests: `frontend/e2e/full-screen.spec.ts` plus the service, toggle and header unit specs.

Acceptance tests: `frontend/e2e/pwa.spec.ts` (published node: manifest, icons, worker, `/api`, storage, offline page, redeploy), `frontend/e2e/install-app.spec.ts` (when the option shows), `frontend/projects/tutti/src/app/service-worker.spec.ts` (registration), `backend/tests/Tutti.Acceptance/InstallableAppTests.cs` (headers, home network) and `tests/pwa-gateway.test.mjs` (gateway). They were seen to fail before the code was written, except the home network and gateway checks, which existing behaviour already met.

Left to check by hand: installing from Edge or Chrome at `https://tutti.local`, and leaving full screen with the real Escape key and F11.

## Verification on main (independent check, 2026-12-24)

Built the production app and ran it as a separate test node on a free port (`http://localhost`, a secure context), driven by Chromium through Playwright and CDP. No defect was found, so no code changed.

1. **Installability.** `Page.getInstallabilityErrors` returned `[]` and `Page.getAppManifest` returned no errors. The manifest, all three icons (192, 512, 512 maskable; `200 image/png`) and `/sw.js` loaded. `/sw.js` was active with scope `/` and controlled the page. The only console error was the Welcome page's own `404` for `/api/factory` (no factory yet); there were no CSP errors and no failed requests.
2. **API, events, downloads.** `/api/health` and `/api/node` returned `200`, the `/api/events` stream opened, and an anchor download of `/api/node` saved. Cache Storage and IndexedDB were empty.
3. **Redeploy and offline.** After stopping the node, changing `index.html` and restarting, a reload showed the new build. After stopping the node, a reload gave `503` and the offline page `Can't reach Tutti on this computer` with **Try again**, and no CSP errors.
4. **Full screen, 1280 px.** Mouse enter and leave, Enter to enter, Space to leave, and `document.exitFullscreen()` called from outside all kept `aria-pressed` and the tooltip in sync. At 390 px with touch there was no button.
5. **Themes.** Light and dark Welcome headers, with the button, were compared with the mocks and matched.
6. `npm test` passed (371 checks). The browser specs `pwa.spec.ts`, `full-screen.spec.ts` and `install-app.spec.ts` are not in it; run on their own they passed 29 of 29.

Still by hand: installing from Edge or Chrome at `https://tutti.local`, and leaving full screen with the real Escape key and F11.

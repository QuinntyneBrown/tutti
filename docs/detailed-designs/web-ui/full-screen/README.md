# Full screen

## Overview

*Full screen* shows the app alone on the display, without the browser's tabs, address bar or the window frame. This feature adds a **Full screen** button to every Tutti app header on desktop computers, in a browser tab and in the installed app. It uses the browser's Fullscreen API on the whole document, so it survives navigation between pages.

The browser also has its own full screen, usually F11. The page is not told about it, so the button does not reflect it.

Status: designed, not yet built (issue 289).

## Description

All parts live in `frontend/projects/components/src/lib/`, one folder per component with separate `.ts`, `.html` and `.scss` files.

- `full-screen/full-screen.service.ts` (`FullScreenService`, root): `available` is true when `document.fullscreenEnabled` is true and `matchMedia('(hover: hover) and (pointer: fine)')` matches, and follows changes to that query. `active` is `document.fullscreenElement !== null`, read on each `fullscreenchange`; the service never assumes the result of its own call, so Escape and browser controls stay correct. `toggle()` calls `document.documentElement.requestFullscreen()` or `document.exitFullscreen()`. A rejection or `fullscreenerror` raises one warning toast through `ToastService`.
- `full-screen-toggle/` (`tutti-full-screen-toggle`): renders nothing, and takes no space, unless `available()`. It is an icon button with `aria-label="Full screen"`, `aria-pressed` from `active()`, the tooltip `Enter full screen` or `Exit full screen`, and the `maximize-2` or `minimize-2` icon added to the library's `Icon`.
- `TopBar`, `SettingsLayout` and `PageLayout` place the toggle directly before `tutti-theme-toggle`. Those three headers cover every app page.

The capability test is used rather than a width test, so a narrow desktop window keeps the button and a phone or tablet never shows it. Dialogs, drawers, menus and toasts are children of the document, so they stay visible in full screen. A full reload, such as the one for a stale build, leaves full screen; the button then shows the real state.

**Testing.** Unit tests stub `matchMedia`, `fullscreenEnabled` and `requestFullscreen`. Playwright covers the button by keyboard and pointer, leaving by `document.exitFullscreen()` as Escape does, refusal, a touch context with no button, and axe at 320 px and desktop in both themes. Leaving with the real Escape key is checked by hand, because headless browsers do not reserve it.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|-------|--------------|-------------|
| `L2-267` | `L1-031` | On a computer whose browser supports it, every app header shall have a **Full screen** button beside the theme toggle, which enters and leaves full screen for the whole app, in a browser tab and in the installed app. |

## Diagrams

The context view shows the two ways out of full screen: the button and the browser.

![C4 context view of full screen](diagrams/c4-context.png)

The container view keeps the whole feature in the component library.

![C4 container view of full screen](diagrams/c4-container.png)

The component view shows the three headers sharing one toggle.

![C4 component view of full screen](diagrams/c4-component.png)

The class view shows that state lives in one root service, so every header agrees.

![Class structure of full screen](diagrams/class.png)

The sequence takes the button's state from the browser in every case.

![Entering and leaving full screen](diagrams/sequence.png)

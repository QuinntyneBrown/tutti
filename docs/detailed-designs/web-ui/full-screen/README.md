# Full screen

## Overview

*Full screen* shows the app alone on the display, without the browser's tabs, address bar or the window frame. This feature adds a **Full screen** button to every Tutti app header on desktop computers, in a browser tab and in the installed app. It uses the browser's Fullscreen API on the whole document, so it survives navigation between pages.

The browser also has its own full screen, usually F11. The page is not told about it, so the button does not reflect it.

One panel can also be maximized: the workflow graph covers the window and, where the browser supports it, goes full screen ([issue 318](../../../issues/318-maximize-workflow-graph.md)).

In [tablet mode](../tablet-mode/README.md), the same button works by touch on every page, including Across the room and inside dialogs ([issue 340](../../../issues/340-tablet-full-screen.md)).

## Description

All parts live in `frontend/projects/components/src/lib/`, one folder per component with separate `.ts`, `.html` and `.scss` files.

- `full-screen/full-screen.service.ts` (`FullScreenService`, root): `available` is true when `document.fullscreenEnabled` is true and `matchMedia('(hover: hover) and (pointer: fine)')` matches, and follows changes to that query. `active` is `document.fullscreenElement !== null`, read on each `fullscreenchange`; the service never assumes the result of its own call, so Escape and browser controls stay correct. `toggle()` calls `document.documentElement.requestFullscreen()` or `document.exitFullscreen()`. A rejection or `fullscreenerror` raises one warning toast through `ToastService`.
- `full-screen-toggle/` (`tutti-full-screen-toggle`) renders an icon button with `aria-label="Full screen"`, `aria-pressed` from `active()`, the tooltip `Enter full screen` or `Exit full screen`, and the `maximize-2` or `minimize-2` icon.
- `TopBar`, `SettingsLayout` and `PageLayout` place the toggle directly before `tutti-theme-toggle`. These standard headers retain the fine pointer check at every width.
- `TABLET_FULL_SCREEN` is true only within `TabletShell`. There, `canToggle(true)` checks `document.fullscreenEnabled` independently of the pointer. `toggle(true)` uses the same check and asks the browser to hide its navigation controls. This leaves the desktop headers and workflow graph rules unchanged.

Without browser support the button occupies no space. Dialogs, drawers, menus and toasts are children of the document, so they stay visible in full screen. A full reload leaves full screen and the button follows the browser.

**Testing.** Unit tests stub `matchMedia`, `fullscreenEnabled` and `requestFullscreen`. Playwright covers the button by keyboard and pointer, leaving by `document.exitFullscreen()` as Escape does, refusal, a touch context with no button, and axe at 320 px and desktop in both themes. Leaving with the real Escape key is checked by hand, because headless browsers do not reserve it.

### Maximize one panel

`maximizable/` (`section[tuttiMaximizable]`, exported as `tuttiMaximizable`) wraps the workflow graph ([L2-292](../../../specs/L2.md#l2-292-maximize-the-workflow-graph)).

- **Covering the window.** `maximized` is a signal. While it is true the host is `position: fixed` over the page, on the overlay layer. The element is not moved or copied, so its cards, focus and drafts are kept.
- **Why not full screen on the element itself.** The browser then shows only that element. The workflow picker, other dialogs and toasts would be invisible, and phones would get nothing. So the browser's full screen is still asked for on the document.
- **Entering.** `FullScreenService.enter()` resolves to whether this call started full screen. A refusal is silent, because the graph already covers the window.
- **Leaving.** The panel leaves full screen only if it started it. When `active` goes from true to false, for example with Escape, the panel is restored. If the graph is restored or destroyed while the request is still open, full screen ends as soon as it starts.
- **Escape.** Without the browser's full screen the panel hears Escape itself. It does nothing when a dialog is open or the key was already used, as `WorkflowCanvas` does when it cancels a connection.
- **Focus and scrolling.** While maximized the host is a modal dialog that keeps Tab inside with the dialogs' `trapTab`. The page behind doesn't scroll, and its scroll position returns afterwards.

`WorkflowPage` puts the button in the graph's bar. While the graph is maximized the page hides the shared parameters, shows its messages inside the graph and doesn't move focus to the prompt of a new step.

![Maximize and restore the workflow graph](diagrams/sequence-maximize.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
|-------|--------------|-------------|
| `L2-267` | `L1-031` | On a computer whose browser supports it, every app header shall have a **Full screen** button beside the theme toggle, which enters and leaves full screen for the whole app, in a browser tab and in the installed app. |
| `L2-292` | `L1-026` | On the page of a workflow run and in the workflow editor, the owner can make the graph fill the whole screen. |
| `L2-305` | `L1-033` | In tablet mode the owner shall always be able to enter and leave full screen in one tap where the browser allows it. This works on this computer and on a paired tablet (L2-304). |

## Diagrams

The context view shows the two ways out of full screen: the button and the browser.

![C4 context view of full screen](diagrams/c4-context.png)

The container view keeps the whole feature in the component library.

![C4 container view of full screen](diagrams/c4-container.png)

The component view shows how the headers and tablet pages share the toggle.

![C4 component view of full screen](diagrams/c4-component.png)

The class view shows that state lives in one root service, so every header agrees.

![Class structure of full screen](diagrams/class.png)

The sequence takes the button's state from the browser in every case.

![Entering and leaving full screen](diagrams/sequence.png)

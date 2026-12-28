# Tablet mode

## Overview

*Tablet mode* at `/tablet` is a second layout of the app for touch at arm’s length: a screen on a treadmill or a tablet on an exercise bike. It has large text, large buttons and one task on each page. The jobs, workflows and rules are those of the standard view ([epic 324](../../../issues/324-epic-tablet-mode.md)).

The owner can enter and leave full screen from any tablet page ([issue 340](../../../issues/340-tablet-full-screen.md)). On the host, **Desktop** returns to Jobs in one tap ([issue 341](../../../issues/341-tablet-desktop-mode.md)) and **Terminal** opens a terminal ready to start Claude ([issue 343](../../../issues/343-tablet-terminal.md)). A tablet on the home network is [paired](../../home-network/pair-a-tablet/README.md) first.

## Description

App parts live in `frontend/projects/tutti/src/app/tablet/`. They load only when the owner opens tablet mode, so the first load of the app hardly grows.

- `tablet-shell/` (`TabletShell`) is around every tablet page. It turns the mode on and off, starts the reading of workflows, and keeps links to jobs and runs in tablet mode.
- `tablet-places/` puts the five places beside the page. It uses `tutti-touch-layout` from the library.
- `tablet-actions/` (`TabletActions`) shows Full screen and, on the host, Desktop and Terminal. Both the navigation and Across the room use it.
- `tablet-now/`, `tablet-jobs/`, `tablet-job/`, `tablet-new-job/`, `tablet-workflows/`, `tablet-run/` and `tablet-setup/` are the pages. `tablet-glance/` is the view for across the room, without the places.
- `HostTerminal` in `host-terminal.ts` asks the node for a terminal, one at a time.
- `TabletMode` in `core/` remembers the choices of this device, sets the size and keeps the screen on.
- `TabletWork` counts and lists what goes on. `TabletDraft` keeps the text of a new job. `ReadAloud` speaks a result.
- `tablet-view.ts` and `run-steps.ts` hold the pure rules: icons, lines under titles, repository tiles, text for the ear and the order of steps. They have unit tests.

The library gains `tutti-touch-layout`, `[tutti-touch-card]`, `a[tutti-touch-count]`, `tutti-dictate` and the `tiles` input of `tutti-segmented-control`.

### Size

One attribute makes everything large. `TabletMode` puts `data-density="tablet"` on `<html>` while a tablet page is open. The tokens then raise the root font size, the small text sizes and every control height. Components are drawn with those tokens in `rem`, so dialogs, toasts, forms and the workflow parts that tablet mode reuses grow without rules of their own. `data-text-size` selects one of three root sizes. On a phone the root size stays at 18 px, so that nothing scrolls sideways.

A few parts need a rule besides size. The answers of a dialog, of a decision and of a pause share the whole row. Toasts have large buttons and stay above the places when those are at the bottom. The links in the dialog for a workflow's inputs are as high as a button.

### What is remembered

`localStorage` holds whether Tutti opens in tablet mode, the text size, the side and whether the screen stays on. Opening a tablet page turns the mode on. Both **Desktop** and **Standard view** turn it off. Only the address `/` follows the choice, so a link to another page still opens that page. When storage is blocked, the choices last until the page is closed.

### Jobs and workflows

Jobs come from `JobsStore`, which follows the job events. Workflows have no events, so `TabletWork` reads the two lists every 4 seconds while tablet mode is open. The rule for what needs the owner is `runRows` of the Workflows page, so both pages count the same.

Failed jobs count for 24 hours. The jobs list has 50 at first. When all of them are from the last 24 hours, `TabletWork` reads the next ones until the number is right.

Each list has its own state. When one can’t be read, the pages say which one and still show the other. Across the room shows dashes instead of numbers then, because nobody stands close enough to read a warning beside an old number.

### Reused parts

A run shows `app-workflow-pause-action`, `app-workflow-notices` and `app-workflow-task-list` from the standard page, and starting asks with `app-workflow-parameter-dialog`. The answers, the review and the resume of a run have one implementation. These parts link to `/jobs/:id` and `/workflows/:id`. `TabletShell` catches a tap on such a link before the router does, and opens the same job or run under `/tablet`.

### New job

The title comes from `JobMetadataGenerator`, as in the New job dialog. Where the owner turned that off in Settings, a local rule supplies it, because tablet mode has no fields for them. A **Model tier** tile group (`tutti-segmented-control` with `tiles`, L2-312 AC7) lets the owner choose `Default`, `Frontier`, `Deep Work`, `Balanced`, or `Fast`; `TabletDraft.modelTier` keeps the choice across tablet navigation and resets after launch. **Do again** reads the earlier job and copies its text, model tier, and repository. It leaves out jobs that must stay on one computer, since this form can’t say so.

`tutti-dictate` uses the browser’s speech input. A browser ends a session after each sentence, so the component starts the next one until **Stop**. Some browsers send the audio to a service of their maker. The page says so before the first tap.

A saved workflow starts with an ID that the browser makes. It keeps the ID while the same start is tried again, so a lost answer doesn’t start two runs. Both the Start confirmation dialog and the parameter dialog show a touch-friendly **Model tier** tile group (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`, L2-313 AC6) initialized from `template.definition.modelTier` so the owner can override the workflow's default tier for that run without mutating the saved template. A new job has no such ID. The button is off while the job is being sent.

### Screen and full screen

The screen stays on with the Wake Lock API. The browser lets go of it when the page is hidden, so `TabletMode` asks again when the page is back. After a refusal the device decides.

`TabletShell` provides `TABLET_FULL_SCREEN` to its descendants. The [shared toggle](../full-screen/README.md) then needs only browser support. The same document stays in full screen across route changes, with the draft and scroll position intact when the owner toggles. Setup uses the common button. Both ways back to the desktop use `FullScreenService.leave()`.

`TouchLayout` pins the projected `[tuttiTouchActions]` group above the scrolling links in landscape and at the chosen end of the bottom bar in portrait. While `OpenDialogs.any()` is true, `TabletActions` removes both controls. The dialog shows Full screen inside its header and keyboard focus trap. The initial focus stays on the field or safe answer. On short screens the body and footer scroll together under the header so large text cannot push the actions out of reach.

`TabletGlance` places the controls beside the clock in a sticky row. A separate link covers the rest of the view and opens Now. Escape opens Now only outside full screen.

### Notifications while using the controls

A series of notifications can cover the controls on a short tablet with large text ([issue 342](../../../issues/342-tablet-notifications.md), L2-305 AC6). `ToastRegion` limits the stack to half the dynamic viewport height less the edge spacing. Each card keeps its own height. Overflow scrolls within the stack, so the owner can reach every Dismiss button and a swipe there does not move the page.

The stack sits above the bottom bar, including both rows on the host. With a side bar, an open dialog or Across the room it sits at the lower edge, away from the controls at the top. In a side bar the host's controls take two rows, so on a short screen the stack also leaves those rows free. Below 640 px a dialog puts the controls under its heading. The stack leaves the heading up to 25% of the viewport height, plus one row of controls and the spacing around them. A rotation recalculates both the available space and the position through CSS. The [notification timers and actions](../job-toasts/README.md) stay with `ToastService` (L2-265). The desktop stack is unchanged.

### Return to desktop mode

`TabletMode.canLeave` checks `THIS_DEVICE` for the owner on this computer. `TabletActions` provides a native button with a monitor icon, the label **Desktop** and the accessible name **Desktop mode**. `TabletPlaces` projects it and Full screen as one group, separate from the five navigation links. In portrait, and below 576 px, the host's actions have their own row above the links, with Full screen at the preferred end. Across the room keeps both controls next to the clock and outside the link to Now.

The button calls `TabletMode.leave()`, then routes to `/jobs`. The **Standard view** link in Setup calls the same method and follows its router link. The method saves only the change to `on`, keeps the other preferences and asks the browser to leave full screen. Routing proceeds even if full screen has already ended. Destroying `TabletShell` stops polling and turns off the tablet sizes and wake lock. The in-memory `TabletDraft` survives the navigation. No API for starting or changing work is involved.

A paired browser gets neither return control. Its route table, server permissions and pairing cookie stay the same. A browser without full screen support still gets Desktop on the host.

### Open a terminal

A page can't start a program, so **Terminal** calls `POST /api/node/terminal` and the node opens the window (L2-307). `TabletActions` draws the button under the same condition as Desktop: the owner on this computer, and no open dialog. `HostTerminal` ignores a second tap until the node has answered. The button uses `aria-disabled` meanwhile, so it keeps the keyboard focus. The window itself is the confirmation. A failure shows one warning, which the next try replaces.

The route belongs to the owner. `RequireOwner` refuses client tokens, the CSRF check refuses other pages, and `TabletRoutes` doesn't list the route, so a paired tablet gets `403`. The node ignores the body. The program, the script and the typed command are constants in `Hosting/HostTerminal.cs`, so no request can choose what is typed.

The command is `claude --dangerously-skip-permissions`. It is typed and waits for Enter.

| | macOS | Windows |
|---|---|---|
| Opens | `open -a Terminal terminal/Tutti.command` | `explorer.exe terminal\Tutti.cmd` |
| Types with | `TIOCSTI`, which puts characters in the terminal's input, then starts the owner's shell | `type.ps1`, which writes keys to the console's input, then starts `cmd` |
| Folder | `$HOME` | `%USERPROFILE%` |
| Can't type | Shows the command to type | Shows the command to type |

The scripts are in the `terminal` folder of the node's data and are written only when their text differs. `open` and Explorer start the window outside the node's process tree. On Windows that takes it out of the tray's job object, which would otherwise close the window when the tray stops. AppleScript could type into Terminal too, but macOS asks for permission to control another app, and a background service can miss that question.

`IProcessEnvironment.HasDesktop` is false for a Windows task that started before sign-in, whose windows nobody can see. The route then answers `409`, as on Linux. A program that fails to start answers `502`. Explorer answers 1 also when it worked, so its exit code is not read.

### Limits

- On the computer itself, tablet mode works on any touch screen connected to it. Another tablet on the home network needs [pairing](../../home-network/pair-a-tablet/README.md) ([L2-304](../../../specs/L2.md)).
- Editing workflows, schedules, priorities, dependencies, factories and clients stay in the standard view.
- The voices that read aloud, and speech input, are those of the browser. Buttons that it can’t offer are not drawn.

**Testing.** `OpenTerminalTests` covers the route with a fake process runner on both systems, and `e2e/tablet-terminal.spec.ts` the button, its sizes and the warning. `e2e/tablet-desktop.spec.ts` covers the return, saved choices, a draft, wake lock cleanup and keyboard access. `e2e/pair-tablet.spec.ts` checks that the paired route boundary still holds. `e2e/tablet-mode.spec.ts` covers the mode, Now, Setup and Across the room. It measures every target and text at 768, 1280 and 1920 px, and runs axe from 320 px in both themes. `e2e/tablet-work.spec.ts` covers jobs, new jobs and workflows by touch alone, with a fake microphone and voice. `tablet-mode.spec.ts`, `tablet-view.spec.ts` and `run-steps.spec.ts` cover the rules.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|-------|--------------|-------------|
| `L2-297` | `L1-033` | Tablet mode is a second layout of the app with five places, large targets and large text. |
| `L2-298` | `L1-033` | Now says whether anything needs the owner and leads there in one tap. |
| `L2-299` | `L1-033` | The owner finds a job, sees how it is doing, and cancels or retries it. |
| `L2-300` | `L1-033` | The owner says or types what to do and starts the job. |
| `L2-301` | `L1-033` | The owner answers a workflow, follows a run and starts a saved one. |
| `L2-302` | `L1-033` | Setup holds the text size, the side, the screen, this computer and the way back. |
| `L2-303` | `L1-033` | Across the room shows three numbers and one line to read from a distance. |
| `L2-305` | `L1-033` | In tablet mode the owner shall always be able to enter and leave full screen in one tap where the browser allows it. This works on this computer and on a paired tablet (L2-304). |
| `L2-306` | `L1-033` | On the computer running Tutti the owner shall be able to switch back to the desktop in one tap from any tablet page. Paired tablets retain tablet mode only (L2-304). |
| `L2-307` | `L1-033`, `L1-023` | On the computer running Tutti the owner shall be able to open a terminal in one tap from any tablet page, with the command that starts Claude already typed. |
| `L2-312` | `L1-006` | AC7. Tablet New job offers large touch tiles for **Model tier** (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`), sends `modelTier` when chosen, and copies `draft.modelTier` in **Do again**. |
| `L2-313` | `L1-026` | AC6. Starting a saved workflow in tablet mode offers large touch tiles for **Model tier** in both the Start confirmation and parameter dialogs, overriding `definition.modelTier` for that run without modifying the template. |

## Diagrams

The context view shows who uses tablet mode, and where.

![C4 context view of tablet mode](diagrams/c4-context.png)

The container view shows the endpoints it uses. Only the one for a terminal is its own.

![C4 container view of tablet mode](diagrams/c4-container.png)

The component view separates the shell, the pages and what they share.

![C4 component view of tablet mode](diagrams/c4-component.png)

The class view shows the state behind the pages.

![Class structure of tablet mode](diagrams/class.png)

The first sequence shows how the mode starts and how a pause is answered.

![Opening tablet mode and answering a workflow](diagrams/sequence.png)

The second sequence shows a job that is spoken and started.

![Speaking and starting a job](diagrams/sequence-new-job.png)

The button follows the browser through navigation and dialogs. When notifications accumulate, the stack scrolls clear of the controls.

![Using full screen throughout tablet mode](diagrams/sequence-full-screen.png)

The return to Jobs keeps the other tablet preferences and releases the screen.

![Leaving tablet mode for the desktop](diagrams/sequence-desktop.png)

The node opens the terminal, and the owner presses Enter.

![Opening a terminal from tablet mode](diagrams/sequence-terminal.png)

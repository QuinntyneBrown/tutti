# Job toasts

## Overview

When a job on the board starts, succeeds, fails or is cancelled, a toast says so in the stack at the bottom right, as in the Magic Patterns Factory screen's toasts. Each toast has an action that opens the job's detail drawer. Screen readers hear these changes once, through the page's polite live region, batched at most every 2 s; the toasts themselves are not read out again.

- **transition** — a job whose status differs from the one it had at the previous load of the jobs list
- **silent toast** — a toast with `announce: false`, rendered `aria-live="off"` inside the polite toast region

## Description

- **`JobToasts`** (`src/app/core/job-toasts.ts`) — a root service the shell injects at start-up. An effect watches `JobsStore.items()` while the store is `ready`, keeps the last status of each job id, and on every later load compares. The first load raises nothing; a job not seen before raises nothing. For each transition it calls `ToastService.show` with `announce: false` and an `onAction` that navigates to `/jobs/<id>`:

  | Status | Tone | Title | Text | Action |
  | --- | --- | --- | --- | --- |
  | Running | info | Job started | `<title> is running on <computer>.` | View job |
  | Succeeded | success | Job succeeded | `<title> · <17m 02s>` | View result |
  | Failed | danger | Job failed | `<title> exited with code <n> on <computer>.`, or `failed: <reason>` | View output |
  | Cancelled | info | Job cancelled | `<title>` | View job |

  Computers are named with `computerName` from `job-view.ts`, the same as the board.
- **Stacking** — `ToastService` keeps every toast, oldest first; `tutti-toast-region` stacks them upward 8 px apart. Every toast, failures included, dismisses after `TOAST_DURATION_MS` (5 s). The pointer and focus each hold the timer (`pause(id, hold)` / `resume(id, hold)`); it restarts with the time left once neither does. The action runs, then the toast dismisses. A failure that has left the screen is still on the job board and in the job's detail.
- **Announcements (L2-056 AC3)** — `JobStatusAnnouncer` sees the same transitions and hands them to `LiveAnnouncer`, which speaks the first at once and gathers what follows into one message at most every 2 s ("2 jobs changed: …"). To keep the polite toast region from reading each toast as well, the library gained `ToastOptions.announce` (default true) and `Toast.announce`, which sets `aria-live="off"` on the toast. Toasts that are the only announcement, such as "Job queued", keep the default.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-056`](../../../../docs/specs/L2.md#l2-056-accessibility) | [`L1-018`](../../../../docs/specs/L1.md#l1-018-accessibility-and-responsive-design) | AC3: given a job status changes, when it is shown in the jobs list, then the change is announced through a polite live region, at most once every 2 s for batched changes. |
| [`L2-034`](../../../../docs/specs/L2.md#l2-034-client-real-time-service) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The UI refreshes in real time from the event stream; the toasts follow each reload of the jobs list. |
| [`L2-265`](../../../../docs/specs/L2.md#l2-265-toast-notifications-dismiss-themselves) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | Every toast dismisses itself after 5 s, paused while hovered or focused. |

## Diagrams

### System context

The node's event stream drives the toasts the person sees.

![System context — Job toasts](diagrams/c4-context.png)

### Containers

The app decides what to say; the component library shows it.

![Containers — Job toasts](diagrams/c4-container.png)

### Components

Two services watch the same list: one shows, one speaks.

![Components — Job toasts](diagrams/c4-component.png)

### Classes

`announce` is the only addition to the library's toast API.

![Classes — Job toasts](diagrams/class.png)

### A job finishes

The toast appears silently; the live region speaks the batch.

![A job finishes — Job toasts](diagrams/sequence.png)

## Notes

- Magic Patterns gives Job started and Job cancelled no action; the issue asks every job toast to open the job, so they carry **View job**.
- Peers are named `node <8 chars>` until peer names arrive with the computers strip (slice 051).
- The failed toast has no exit code on the job summary; it reads the code from the summary's `reason` ("exit code 1").
- Mocks: `docs/mocks/notifications/job-toast` (started, succeeded, failed, cancelled, deduplicated, with-action, stacked).

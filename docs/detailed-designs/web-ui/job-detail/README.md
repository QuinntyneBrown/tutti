# Job detail drawer

## Overview

Selecting a job row, or opening `/jobs/:id` from a link or a toast, draws the job detail drawer over the factory page. It follows the Magic Patterns JobDetailDrawer of the Tutti App design: the kind, status and priority above the title, the status track, the facts (computer, time, attempt, repository, capabilities, who queued it, what it runs after and what waits on it, the result), the prompt, the history and the output beside them. Closing returns to `/jobs` with the list's filters. An unknown id shows the "Job not found" page.

- **detail state** — `idle`, `loading`, `ready`, `not-found` or `error`, kept by `JobDetailStore`
- **history** — the job's ledger events from `GET /api/jobs/{id}/events` (L2-053), heartbeats left out
- **scope** — the `job:<id>` key the real-time stream sends when the job changes (L2-034)

## Description

- **Route** — `/jobs/:id` is a lazy child route of the factory page (`loadComponent`, its own chunk, L2-052). The router binds `id` to the component input (`withComponentInputBinding`).
- **`JobDetailStore`** (`src/app/core/job-detail-store.ts`) — `open(id)` resets the state to `loading` and fetches `GET /api/jobs/{id}` and `GET /api/jobs/{id}/events` together. A `404` sets `not-found`; any other failure sets `error` (or keeps `ready` when a job is already shown). On success it opens the output stream `GET /api/jobs/{id}/output` (see [Output log and local output stream](../../output/local-output/README.md)): `snapshot` replaces the lines, `output` appends them, `end` closes the stream, and an ended stream is opened again when the job is seen `Running`. A `generation` counter drops answers for a job that is no longer open. When `RealtimeEvents.changes` contains `job:<id>`, it reloads. `close()` clears everything.
- **`JobDetail`** (`src/app/jobs/job-detail/`) — `tutti-drawer` (wide, unpadded, `role=dialog`, `aria-modal`, focus trap, Escape closes) with `tutti-kind-tag`, `tutti-status-label` (shown as `Cancelling` while a cancel is pending) and `tutti-priority-tag` in the eyebrow. The body is `tutti-status-track`, a `tutti-description-list` of `tutti-fact` rows, a `<details>` prompt, a `tutti-drawer-section` "History" and `tutti-output-log` ("Live output · Streaming from …" while running, "Output · From … · n lines" after). Computers are named from `NodeInfoStore` for this computer and `computer <8 chars>` for peers until peer names arrive with slice 051. Dependency titles come from `JobsStore`; each is a link to its own drawer.
- **States** — loading shows `tutti-skeleton` rows with `aria-busy`; error shows a danger `tutti-inline-message` "Couldn't load the job." with **Try again**; a failed job leads with "Failed on attempt n of m · the agent exited with code c."; a cancelled job with its reason.
- **Job not found (AC4)** — `FactoryPage` swaps its main content for `tutti-error-page` "Job not found" with **Back to jobs** (`routerLink="/jobs"`) while `JobDetailStore.state()` is `not-found`; the drawer renders nothing.
- **Cancel and Retry (AC3, AC5)** — shown only when the status allows them, so a `Succeeded` job never shows either. **Cancel job** and its dialog are described in [Cancel jobs across the factory](../../lifecycle/cancel/README.md); **Retry** is described in [Retry failed and cancelled jobs](../../lifecycle/retry/README.md).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-038`](../../../../docs/specs/L2.md#l2-038-job-detail-drawer) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | `/jobs/:id` opens the job detail drawer over the factory page; closing it returns to `/jobs`. The drawer shows the job's kind, status and title, its status track, the draft fields, the computer and attempt history, timestamps, dependencies, the result, and a live output panel. **Cancel job** and **Retry** appear only when the status allows them. |
| [`L2-053`](../../../../docs/specs/L2.md#l2-053-structured-logs-and-job-audit) | [`L1-017`](../../../../docs/specs/L1.md) | The job detail API returns the job's full event history, with the origin node and time of each event; the drawer lists it. |

## Diagrams

### System context

The person opens a job from the factory page or a link.

![System context — Job detail drawer](diagrams/c4-context.png)

### Containers

The drawer is a lazy chunk; the event stream tells it when to reload.

![Containers — Job detail drawer](diagrams/c4-container.png)

### Components

The store is shared: the drawer reads it, and the factory page shows "Job not found" from it.

![Components — Job detail drawer](diagrams/c4-component.png)

### Classes

One store holds the open job; the component derives every fact from signals.

![Classes — Job detail drawer](diagrams/class.png)

### Open a job

A 404 shows the not-found page; a 200 draws the drawer and starts reading output.

![Open a job — Job detail drawer](diagrams/sequence.png)

## Notes

- Live output (L2-038 AC1, AC2) comes with slices 062 and 063; Cancel (AC5) with 054 ([design](../../lifecycle/cancel/README.md)); Retry with 055 ([design](../../lifecycle/retry/README.md)).
- The earlier scheme `/?job=<id>` was replaced by `/jobs/:id`, as in L2-038.
- Mocks: `docs/mocks/dialogs/job-detail` (default, busy, succeeded, failed, job-failed, cancelling, not-found). Design system: `drawer`, `status-track`, `description-list`, `output-log`, `error-page`.

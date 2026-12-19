# Job board

## Overview

The Jobs region is where people watch the factory work. Following the Magic Patterns Factory screen, it is a single list rather than four card columns: status tabs (All, Blocked, Queued, Running, Done) with counts, a search box and a kind filter, then one row per job with its kind, title and priority, computer, a four-segment status track and a live timer. The columns of L2-036 survive as the tabs, the sort order and the track.

- **column** — Blocked, Queued, Running or Done; Done groups Succeeded, Failed and Cancelled
- **status track** — four segments, one per column, filled up to where the job is

## Description

- **`JobList`** (`src/app/jobs/job-list/`) — reads `JobsStore.items` and filters on the client by status tab, kind and a title search, so a job of another kind arriving through the stream never changes the result count (AC2). Rows sort by column, then newest first. Filters start from and are written back to the URL query (`status`, `kind`, `q`) with `history.replaceState`. States: loading (skeleton rows, `aria-busy`), error ("Couldn't load jobs", Try again calls `JobsStore.load()`), empty ("No jobs yet" with New job, AC4), no results ("No jobs match" with Clear filters).
- **`JobRow`** (`src/app/jobs/job-row/`) — a button per job emitting `open(jobId)` for the detail drawer (slice 026). The note under the title reads "Waits for N jobs" when blocked, "Attempt n of m · queued 5 min ago" when queued, or the reason when failed or cancelled. The computer is this node's name when it ran here, otherwise a short id until peers are known (slice 044). The time is elapsed for a running job, ticking from the shared `Clock`, and total run time when done (AC1).
- **`StatusTrack`** (`src/app/jobs/status-track/`) — four `.status-track__segment` spans; a job without dependencies shows Blocked as skipped; Running sweeps (no motion under `prefers-reduced-motion`); Done is green, Signal or grey by outcome.
- **`Clock`** (`src/app/core/clock.ts`) — one `now` signal updated every second for the whole page, and `duration(ms)` formatting `m:ss` or `h:mm:ss`.
- **API contract** — `JobBoardContractTests` checks the fields and spellings the list relies on in `GET /api/jobs` and `GET /api/node`; null fields are left out by the API and treated as null by the client.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-036`](../../../../docs/specs/L2.md#l2-036-job-board) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | `/jobs` shows all jobs in columns `Blocked`, `Queued`, `Running` and `Done` (Succeeded, Failed and Cancelled), with filters for kind, status, node and text search, and a **New job** button. Each card shows title, kind, priority, node (when claimed), attempt count, and elapsed or total time. The board refreshes in real time (L2-034). |

## Diagrams

### System context

The person watches jobs from every computer in one list.

![System context — Job board](diagrams/c4-context.png)

### Containers

The list reloads from the API whenever the jobs scope changes.

![Containers — Job board](diagrams/c4-container.png)

### Components

Filtering is a computed signal over the store.

![Components — Job board](diagrams/c4-component.png)

### Classes

Inputs flow down as signals; the row only emits open.

![Classes — Job board](diagrams/class.png)

### A peer adds a job while a kind filter is on

The store reloads, the computed list filters it out, and the count stays.

![A peer adds a job while a kind filter is on — Job board](diagrams/sequence.png)

## Notes

- Layout follows Magic Patterns (one list with status tabs) and behaviour follows L2-036 (columns, filters, timers, empty state); the old four-column board stays in the design system marked as superseded.
- Done paging and virtualization (AC3) come with slice 024; the node filter waits for peers (slice 044).

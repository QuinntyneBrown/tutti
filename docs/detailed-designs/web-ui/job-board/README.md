# Job board

## Overview

The Jobs region is where people watch the factory work. Following the Magic Patterns Factory screen, it is a single list rather than four card columns: status tabs (All, Blocked, Queued, Running, Done) with counts, a search box and a kind filter, then one row per job with its kind, title and priority, computer, a four-segment status track and a live timer. The columns of L2-036 survive as the tabs, the sort order and the track. It stays fast with 1,000 jobs: done jobs arrive 50 at a time with Show more, long lists are virtualized, and the initial bundle has a compressed budget.

- **column** — Blocked, Queued, Running or Done; Done groups Succeeded, Failed and Cancelled
- **status track** — four segments, one per column, filled up to where the job is

## Description

- **`JobList`** (`src/app/jobs/job-list/`) â€” reads `JobsStore.items` and filters on the client by status tab, kind and a title search, so a job of another kind arriving through the stream never changes the result count (AC2). Rows sort by column, then newest first. Filters start from and are written back to the URL query (`status`, `kind`, `q`) with `history.replaceState`. States: loading (skeleton rows, `aria-busy`), error ("Couldn't load jobs", Try again calls `JobsStore.load()`), empty ("No jobs yet" with New job, AC4), no results ("No jobs match" with Clear filters).
- **Paging (`JobsStore`)** — a reload fetches every active job (`status=active`, 200 a page, following `nextCursor`) and the newest done jobs (`status=done`, 50, or as many as were already shown, up to 200). `loadMoreDone()` fetches the next 50 with the saved cursor and appends them. `doneTotal` is the server's count, which the Done tab shows; `hasMoreDone` drives the **Show more** button under the list (AC3). A newer reload wins over an older one that answers late.
- **Virtualization** — when more than 100 rows are shown, `JobList` renders them through the CDK `cdk-virtual-scroll-viewport` with a fixed 57px row height, so the DOM holds about 30 rows whatever the count (L2-052).
- **`JobRow`** (`src/app/jobs/job-row/`) â€” a button per job emitting `open(jobId)` for the detail drawer (slice 026). The note under the title reads "Waits for N jobs" when blocked, "Attempt n of m Â· queued 5 min ago" when queued, or the reason when failed or cancelled. The computer is this node's name when it ran here, otherwise a short id until peers are known (slice 044). The time is elapsed for a running job, ticking from the shared `Clock`, and total run time when done (AC1).
- **`StatusTrack`** (`src/app/jobs/status-track/`) â€” four `.status-track__segment` spans; a job without dependencies shows Blocked as skipped; Running sweeps (no motion under `prefers-reduced-motion`); Done is green, Signal or grey by outcome.
- **`Clock`** (`src/app/core/clock.ts`) â€” one `now` signal updated every second for the whole page, and `duration(ms)` formatting `m:ss` or `h:mm:ss`.
- **API contract** â€” `JobBoardContractTests` checks the fields and spellings the list relies on in `GET /api/jobs` and `GET /api/node`; null fields are left out by the API and treated as null by the client.
- **Budget** — `npm run build` runs `scripts/check-bundle.mjs`, which gzips every script and stylesheet `index.html` loads and fails above 300 KB (L2-052 AC1; 105.7 KB today). Angular's own budget stays on raw size as a backstop. Dialogs and drawers are loaded with `@defer` when they arrive (slices 025, 026).
- **Measurement** — `scripts/perf-board.py <url> <chrome> [--seed]` seeds 1,000 jobs, opens the page in Chrome through Playwright, and reports Largest Contentful Paint and the longest task while scrolling (L2-052 AC2). On this development machine: LCP 68-136 ms, no long tasks, 29 rows in the DOM for 1,000 jobs.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-036`](../../../../docs/specs/L2.md#l2-036-job-board) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | `/jobs` shows all jobs in columns `Blocked`, `Queued`, `Running` and `Done` (Succeeded, Failed and Cancelled), with filters for kind, status, node and text search, and a **New job** button. Each card shows title, kind, priority, node (when claimed), attempt count, and elapsed or total time. The board refreshes in real time (L2-034). |
| [`L2-052`](../../../../docs/specs/L2.md#l2-052-web-ui-performance) | [`L1-015`](../../../../docs/specs/L1.md#l1-015-performance-and-scalability) | The initial JavaScript bundle is no more than 300 KB compressed, routes are lazy-loaded, and the job board renders 1,000 cards with list virtualization. |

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

### Show more

The cursor from the last done page fetches the next 50.

![Show more — Job board](diagrams/paging.png)

## Notes

- Layout follows Magic Patterns (one list with status tabs) and behaviour follows L2-036 (columns, filters, timers, empty state); the old four-column board stays in the design system marked as superseded.
- The node filter waits for peers (slice 044).
- **Cut-over to `@tutti/components` (major-fixes).** The board now lives in `factory/jobs-panel/` on the library `tutti-job-list`, `tutti-status-tabs`, `tutti-status-track`, `tutti-text-field` and `tutti-select`; `jobs/job-list`, `jobs/job-row`, `jobs/status-track` and `jobs/columns.ts` are gone. Behaviour is unchanged: sort Blocked, Queued, Running, Done, newest first; filters in the URL (now written through the Router with `replaceUrl`); Done counts `doneTotal`; **Show more** with "n of m done jobs shown"; virtualization above 100 rows moved into the library `JobList` (`virtualFrom`, `rowHeight`; `@angular/cdk` is a peer dependency). Row wording comes from `core/job-view.ts` (MP): a blocked job names what it waits for, and a done job shows its finish clock time. A row opens the job detail drawer at `/jobs/:id` (L2-038) rather than `?job=<id>`, keeping the query; the drawer (`jobs/job-detail/`, lazy route) is the library `tutti-drawer` with description list, status track, history and `tutti-output-log`, and an unknown id is the factory page's "Job not found".

# Job board

## Overview

The Jobs region is where people watch the factory work. Following the Magic Patterns Factory screen, it is a single list rather than four card columns: status tabs (`All`, `Blocked`, `Queued`, `Running`, `Done`, `Failed`) with counts, a search box, a **Computer** filter and, once client programs are in use, a **Sent by** filter, then one row per job with its title and priority, who sent it, computer, a four-segment status track and a live timer. The columns of L2-036 survive as the tabs, the sort order and the track. It stays fast with 1,000 jobs: done and failed jobs arrive 50 at a time with Show more, long lists are virtualized, and the initial bundle has a compressed budget.

- **column** — Blocked, Queued, Running or Done; Done groups Succeeded, Failed and Cancelled, while Failed filters directly to Failed jobs
- **status track** — four segments, one per column, filled up to where the job is
- **computer** — the Tutti node that claimed a job (`job.node`), resolved from `NodeInfoStore` and `PeersStore`
- **sender** — the client program that sent a job (L2-063), or the Tutti app when there is none

## Description

**Jobs default (388, L2-262)** keeps the optional URL choice separate from the resolved computer ID. Without a choice, match the node as soon as identity loads. Use that ID for rows and server paging. Keep the implicit default out of the URL. Clear filters selects all computers explicitly with `node=all`.

**Activity (386, L2-036 AC11)** starts with a panel-local self selection. Resolve self from NodeInfoStore and exclude unassigned rows while identity loads. Merge known peers with assigned IDs from loaded jobs. Filter by assignment before activityOf sorts and caps the feed. All includes unassigned jobs. Jobs queries and pagination stay independent.

For [L2-309](../../../specs/L2.md#l2-309-jobs-without-classification-and-repository-visibility), resolve the target from each selected state after paging using the detail resolver. Omit it for client requests. The row uses owner/name and the supplied ref under the title. Without a target, retain the safe explicit repository label or omit it. Live changes reload the same page. The entire row opens job detail.


- **`JobList`** (`src/app/jobs/job-list/`) — reads `JobsStore.items` and filters on the client by status tab, computer and title search, so a job on another computer arriving through the stream never changes the result count (AC2). Rows sort by column, then newest first. Filters start from and are written back to the URL query (`status`, `q`) with `history.replaceState`. States: loading (skeleton rows, `aria-busy`), error ("Couldn't load jobs", Try again calls `JobsStore.load()`), empty ("No jobs yet" with New job, AC4), no results ("No jobs match" with Clear filters).
- **Paging (`JobsStore`)** — a reload fetches every active job (`status=active`, 200 a page, following `nextCursor`), the newest done jobs (`status=done`, 50, or as many as were already shown, up to 200), and the newest failed jobs (`status=failed`, 50, or as many as were already shown, up to 200). `loadMoreDone()` and `loadMoreFailed()` fetch the next 50 with their saved cursors and append them. `doneTotal` and `failedTotal` hold the server totals shown on the Done and Failed tabs; `hasMoreDone` and `hasMoreFailed` drive the **Show more** button under the list (AC3, L2-262 AC1). When a specific computer (`node`) is selected and the global done or failed list has unloaded server pages, `JobsStore.selectNode(nodeId)` fetches `GET /api/jobs?status=done&node=<id>` and `GET /api/jobs?status=failed&node=<id>` (only for valid GUIDs) and keeps node-scoped cursors for **Show more**. A newer reload wins over an older one that answers late.
- **Failed tab and Computer filter (issue 283, L2-262)** — `StatusFilter` adds `'failed'`, keeping `statusFilterOf()` on the four board groups (`blocked`, `queued`, `running`, `done`) so `All` and `Done` continue to group and sort all terminal jobs newest completed first. `JobsPanel` reads `JobsStore.failedItems()` (or node-scoped `nodeFailed()`) when `status` is `'failed'`, and renders a **Computer** select (`.job-filters__computer`) listing `all computers`, this computer first, then every known peer and any computer referenced by loaded jobs sorted by name. Selecting a computer stores `node=<nodeId>` in the URL (preserved across `/jobs/:id` navigation) and filters `matches()` to `job.node === node`. The no-results line names every filter in force (`Nothing [status] [on Computer] [from Name | queued in the Tutti app] [matches "q" | right now]`), and **Clear filters** resets status and uses `node=all`. `ComputersPanel` no longer renders the unstyled Troubleshoot link (`/diagnostics`).
- **Failed within and computer groups (issue 287, L2-264)** — on the Failed tab `JobsPanel` shows a **Failed within** select (`.job-filters__within`) built from `FAILED_WINDOWS` (15, 30, 60, 360, 1,440 and 10,080 minutes), `any time` by default and kept in the URL as `within`. `windowInForce` is null on every other tab, so the choice neither filters nor stays in the URL there. `matches()` compares `completedAt` with `Clock.now()` less the window, so jobs age out each second without a request. The **Computer** select lists `this computer` (its node id), `this computer only jobs` (`node=local-only`, from `localOnly`) and `other computers` (`node=others`, claimed by any other node) before the named peers. When older pages exist, `JobsStore.selectNode(node, within)` loads the same scope from the server: a group goes as `place`, a computer as `node`, and the window as `within` on failed jobs only. A window with no computer asks for failed jobs alone. The Failed tab keeps its overall total; the count beside the filters is what is listed.
- **Server filters** — `JobQueries` measures `within` from the job's own `completedAt` in the stored state, not `updated_hlc`, because a callback attempt moves the latter. `place=others` means a node other than this one, so unclaimed jobs are left out. Both are validated in `JobEndpoints` and keep the client restriction of L2-062.
- **Virtualization** — when more than 100 rows are shown, `JobList` renders them through the CDK `cdk-virtual-scroll-viewport` with a fixed 57px row height, so the DOM holds about 30 rows whatever the count (L2-052).
- **`JobRow`** (`src/app/jobs/job-row/`) — a button per job emitting `open(jobId)` for the detail drawer (slice 026). The note under the title reads "Waits for N jobs" when blocked, "Attempt n of m · queued 5 min ago" when queued, or the reason when failed or cancelled. The computer is this node's name when it ran here, otherwise a short id until peers are known (slice 044). The time is elapsed for a running job, ticking from the shared `Clock`, and total run time when done (AC1).
- **`StatusTrack`** (`src/app/jobs/status-track/`) — four `.status-track__segment` spans; a job without dependencies shows Blocked as skipped; Running sweeps (no motion under `prefers-reduced-motion`); Done is green, Signal or grey by outcome.
- **`Clock`** (`src/app/core/clock.ts`) — one `now` signal updated every second for the whole page, and `duration(ms)` formatting `m:ss` or `h:mm:ss`.
- **API contract** — `JobBoardContractTests` checks the fields and spellings the list relies on in `GET /api/jobs` and `GET /api/node`; null fields are left out by the API and treated as null by the client.
- **Budget** — `npm run build` runs `scripts/check-bundle.mjs`, which gzips every script and stylesheet `index.html` loads and fails above 300 KB (L2-052 AC1; 105.7 KB today). Angular's own budget stays on raw size as a backstop. Dialogs and drawers are loaded with `@defer` when they arrive (slices 025, 026).
- **Who sent each job (issue 099, L2-063)** — `GET /api/jobs` carries each job's `client` (id, the name it had when it sent the job, and `cli` or `web` from whether the token has allowed origins). `jobRowOf` (`core/job-view.ts`) gives the library row a `sender`, which `tutti-job-list` shows before the source: a terminal or app window icon, a visually hidden "From ", the name, and " · ". A job queued in the Tutti app shows nothing extra.
- **Sent by filter** — `JobsPanel` shows it only when a listed job came from a client (AC5); while it is hidden, a `sender` in the URL is ignored. It loads the client tokens (`ClientTokensStore.load(true)`) so a client with no job in the list can still be chosen. The options are "all senders", "Tutti app", then each client by name: the union of the clients on listed jobs (newest name) and the tokens that are not revoked, sorted by name. `matches()` keeps jobs with no client for `app`, and jobs whose `client.id` equals the choice otherwise. The choice is written to the URL as `sender` with the other filters, and **Clear filters** resets it. The no-results line names every filter in force: "Nothing [status] [from Name | queued in the Tutti app] [matches "q" | right now]", such as "Nothing from Invoice bot right now."
- **Measurement** — `scripts/perf-board.py <url> <chrome> [--seed]` seeds 1,000 jobs, opens the page in Chrome through Playwright, and reports Largest Contentful Paint and the longest task while scrolling (L2-052 AC2). On this development machine: LCP 68-136 ms, no long tasks, 29 rows in the DOM for 1,000 jobs.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-036`](../../../../docs/specs/L2.md#l2-036-job-board) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | `/jobs` shows all jobs in columns `Blocked`, `Queued`, `Running` and `Done` (Succeeded, Failed and Cancelled), with filters for status, node and text search, and a **New job** button. Each card shows title, priority, node (when claimed), attempt count, and elapsed or total time. The board refreshes in real time (L2-034). |
| [`L2-063`](../../../../docs/specs/L2.md#l2-063-show-which-client-sent-each-job) | [`L1-020`](../../../../docs/specs/L1.md) | Each row names the client that sent the job, with a command-line or web-app icon, and the board filters by who sent it, Tutti app included. |
| [`L2-052`](../../../../docs/specs/L2.md#l2-052-web-ui-performance) | [`L1-015`](../../../../docs/specs/L1.md#l1-015-performance-and-scalability) | The initial JavaScript bundle is no more than 300 KB compressed, routes are lazy-loaded, and the job board renders 1,000 cards with list virtualization. |
| [`L2-262`](../../../../docs/specs/L2.md#l2-262-failed-tab-computer-filter-and-clean-computers-panel) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The Jobs panel shall provide a `Failed` status tab with server-backed counts and paging, a **Computer** filter (`?node=`) with server-backed older history, and a Computers panel free of the unstyled Troubleshoot link. |
| [`L2-264`](../../../../docs/specs/L2.md#l2-264-failed-time-window-and-computer-groups) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The Failed tab offers an optional **Failed within** window, and **Computer** groups jobs by this computer, other computers and This computer only, both filtered by the server for older history. |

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

### A peer adds a job while a computer filter is on

The store reloads, the computed list filters it out, and the count stays.

![A peer adds a job while a computer filter is on — Job board](diagrams/sequence.png)

### Filter by who sent the job

The Sent by choice goes into the URL and the computed list; an empty result names the client.

![Filter by who sent the job — Job board](diagrams/sender.png)

### Filter by failed status and computer

The Failed tab reads server-backed failed jobs; choosing a computer writes `?node=<id>` to the URL, filters the list, and loads older server pages for that computer when more than 50 jobs exist.

![Filter by failed status and computer — Job board](diagrams/failed-and-computer.png)

### Filter failures by window and computer group

The panel filters what is loaded at once; the store asks the server for the same scope when older pages exist.

![Filter failures by window and computer group — Job board](diagrams/failed-window.png)

### Activity on a live update

![Activity selection](diagrams/activity.png)

### Show more

The cursor from the last done page fetches the next 50.

![Show more — Job board](diagrams/paging.png)

## Notes

- Layout follows Magic Patterns (one list with status tabs) and behaviour follows L2-036 (columns, filters, timers, empty state); the old four-column board stays in the design system marked as superseded.
- The computer filter (`?node=`) arrived in [283](../../../issues/283-job-board-filters.md) alongside the `Failed` tab and the cleanup of the Computers panel.
- **Cut-over to `@tutti/components` (major-fixes).** The board now lives in `factory/jobs-panel/` on the library `tutti-job-list`, `tutti-status-tabs`, `tutti-status-track`, `tutti-text-field` and `tutti-select`; `jobs/job-list`, `jobs/job-row`, `jobs/status-track` and `jobs/columns.ts` are gone. Behaviour is unchanged: sort Blocked, Queued, Running, Done, newest first; filters in the URL (now written through the Router with `replaceUrl`); Done counts `doneTotal`; **Show more** with "n of m done jobs shown"; virtualization above 100 rows moved into the library `JobList` (`virtualFrom`, `rowHeight`; `@angular/cdk` is a peer dependency). Row wording comes from `core/job-view.ts` (MP): a blocked job names what it waits for, and a done job shows its finish clock time. A row opens the job at `/jobs/:id` (L2-038) rather than `?job=<id>`, keeping the query. Since issue 099 that is the job's own page ([Job page](../job-detail/README.md)), whose **Jobs** link returns to the board with the same query.

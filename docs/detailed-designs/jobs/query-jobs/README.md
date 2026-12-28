# Query jobs and job history

## Overview

The job board and job detail views read the factory's jobs from the local node. A factory can hold thousands of jobs, so lists are filtered and paged with a stable cursor rather than loaded whole, and the Done column shows the most recently finished jobs first. The detail view also needs the job's full audit trail: every ledger event in the order every node applies them.

- **cursor** — an opaque base64url token holding the sort key and job ID of the last item on a page; the next page starts strictly after it
- **status group** — `done` (Succeeded, Failed, Cancelled) or `active` (Blocked, Queued, Running), in addition to single statuses

## Description

- **`GET /api/jobs`** (`backend/src/Tutti.Node/Api/JobEndpoints.cs`) — query parameters `status` (a status name or group), `node`, `q` (case-insensitive text in the title), `limit` (1-200, default 50) and `cursor`. It answers `{ items, total, nextCursor }`; `total` counts every match ignoring the cursor, so the board can show a result count. Unknown values answer `400` with problem details.
- **`JobQueries`** (`backend/src/Tutti.Node/Ledger/JobQueries.cs`) — SQL over the `jobs` read model with keyset paging: `ORDER BY key DESC, job_id DESC` and, after a cursor, `key < k OR (key = k AND job_id < id)`. The key is `updated_hlc` (when the job ended) for terminal statuses and `created_hlc` otherwise, so pages stay stable while new jobs arrive. The `LIKE` pattern escapes `%`, `_` and `\`.
- **`JobSummary`** — the card fields: ID, title, optional resolved GitHub owner/name (owner API only, L2-309), priority, status, node, attempts used and allowed, cancel flag, reason, created/started/completed times, dependencies and the repository (URL and ref, for the row's `repo@ref`, L2-036 AC7). The prompt is left out of lists.
- **`GET /api/jobs/{id}`** — the full `JobState`, including the draft and result; `404` with problem details for an unknown ID.
- **`GET /api/jobs/{id}/events`** — every stored event for the job, sorted by `EventOrder` (HLC timestamp, origin, sequence), each with its `type`, `origin`, `sequence`, `timestamp` and wall-clock `at` (L2-053 AC2); `404` when the job has no events.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-036`](../../../../docs/specs/L2.md#l2-036-job-board) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | `/jobs` shows all jobs in columns `Blocked`, `Queued`, `Running` and `Done` (Succeeded, Failed and Cancelled), with filters for status, node and text search, and a **New job** button. Each card shows title, priority, node (when claimed), attempt count, and elapsed or total time. The board refreshes in real time (L2-034). |
| [`L2-053`](../../../../docs/specs/L2.md#l2-053-structured-logs-and-job-audit) | [`L1-017`](../../../../docs/specs/L1.md#l1-017-observability) | The node writes structured JSON logs (rolling daily, kept 14 days) with timestamp, level, category, node ID and, where relevant, job ID and peer ID. The job detail API returns the job's full event history, with the origin node and time of each event. |

## Diagrams

### System context

The UI reads jobs only from its own node, which holds the whole ledger.

![System context — Query jobs and job history](diagrams/c4-context.png)

### Containers

Queries read the `jobs` read model and `ledger_events`.

![Containers — Query jobs and job history](diagrams/c4-container.png)

### Components

Lists go through `JobQueries`; single jobs and history through `LedgerStore`.

![Components — Query jobs and job history](diagrams/c4-component.png)

### Class structure

A page holds summaries, the total and the next cursor.

![Class structure — Query jobs and job history](diagrams/class.png)

### Page through the Done column

The second request continues strictly after the last job of the first page.

![Page through the Done column — Query jobs and job history](diagrams/sequence-paging.png)

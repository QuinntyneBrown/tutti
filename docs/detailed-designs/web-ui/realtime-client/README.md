# Client real-time service and stores

## Overview

The factory page stays current by listening to `/api/events` and reloading only what changed. One service per tab owns the stream: it gathers bursts, survives dropped connections, and tells signal-based stores which scopes changed. Stores reload their view from the API; drafts the person is typing are never touched.

- **batch window** — the 50 ms after the first `data-changed` event during which further scopes are gathered into one emission
- **store** — a root service holding signals for one view of the API, such as the jobs list

## Description

- **`RealtimeEvents`** (`src/app/core/realtime-events.ts`) — `start()` opens one `EventSource('/api/events')` for the tab; a second call does nothing. `data-changed` scopes are added to a pending set and emitted on `changes` 50 ms after the first one. On `error` it closes the source and retries after 1, 2, 4, 8, 16 then 30 s; a `ready` resets the backoff. The window's `online` event cancels a pending retry and reconnects at once. The first `ready` after a lost connection emits every top-level scope (`jobs`, `node`, `peers`, `factory`) once, so each store reloads once. The `EVENT_SOURCE` token lets tests supply `FakeEventSource`.
- **`JobsStore`** (`src/app/core/jobs-store.ts`) — `items`, `total` and `state` signals loaded from `GET /api/jobs?limit=200`; reloads when a batch contains `jobs`. Slices 023 and 024 add filters and paging.
- **`NodeInfoStore`** — reloads `GET /api/node` on the `node` scope. A `PeersStore` follows the same pattern in the mesh slices.
- **`JobDraftStore`** (`src/app/core/job-draft-store.ts`) — the New job dialog's unsaved values and a `dirty` signal. It subscribes to no scope, so no change event can overwrite what the person typed (AC3).
- **Startup** — `App` calls `RealtimeEvents.start()` once; stores subscribe in their constructors.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-034`](../../../../docs/specs/L2.md#l2-034-client-real-time-service) | [`L1-011`](../../../../docs/specs/L1.md#l1-011-real-time-ui-updates) | The Angular `RealtimeEventsService` keeps one `EventSource('/api/events')` per tab, reconnects with backoff from 1 s up to 30 s after an error, reconnects at once when the browser's `online` event fires, gathers `data-changed` bursts over a 50 ms window into one set of scopes, and emits that set. Stores reload only the views for those scopes, and never overwrite a form that has unsaved changes. |

## Diagrams

### System context

The tab listens to its own node and reloads from the same node's API.

![System context — Client real-time service and stores](diagrams/c4-context.png)

### Containers

The stream tells the app what to reload; the API supplies the data.

![Containers — Client real-time service and stores](diagrams/c4-container.png)

### Components

Stores filter the batched scopes they own.

![Components — Client real-time service and stores](diagrams/c4-component.png)

### Classes

The service keeps all timers private; stores expose signals.

![Classes — Client real-time service and stores](diagrams/class.png)

### Drop, back online, reload once

The online event skips the backoff; the next ready triggers one reload of every store.

![Drop, back online, reload once — Client real-time service and stores](diagrams/sequence.png)

## Notes

- A node restart invalidates the session (021); the browser's EventSource then fails and reconnects with backoff. Refreshing the session cookie before reconnecting is part of the error handling in slice 026's shared HTTP handling.

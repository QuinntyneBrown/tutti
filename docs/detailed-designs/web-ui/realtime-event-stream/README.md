# Real-time event stream

## Overview

The factory page must change the moment a job does, without polling. The node tells each open browser tab which parts of its state changed through a Server-Sent Events stream at `GET /api/events`. Events name scopes only, so the stream never carries job content, and every subscriber has a small fixed buffer, so a stalled tab cannot make the node grow.

- **scope** — a name for a part of the UI's data: `jobs`, `job:<id>`, `peers`, `node` or `factory`
- **subscriber** — one open `/api/events` response and its bounded buffer

## Description

- **`RealtimeHub`** (`src/Tutti.Node/Realtime/RealtimeHub.cs`) — a singleton holding the open subscriptions. `Subscribe()` creates a bounded channel of 64 scope sets in `DropOldest` mode; `Broadcast(scopes)` writes to each without waiting. Disposing a subscription removes it.
- **`RealtimeNotifier`** — the production `IRealtimeNotifier`; `Publish` broadcasts to the hub. In tests `FakeRealtimeNotifier` records each publish and forwards it to the hub, so the seam stays faked (L2-057) while the stream can be exercised end to end.
- **`LedgerChangeFeed`** — a hosted service that listens to `LedgerStore.JobChanged`, which fires after every committed change whether a local request or (from slice 044) a mesh event caused it, and publishes `jobs` and `job:<id>`.
- **`GET /api/events`** (`src/Tutti.Node/Api/EventEndpoints.cs`) — returns `401` unless the request carries a session issued by this process (`LocalSession.HasValidSession`: the CSRF cookie must be the HMAC of the session cookie, since `EventSource` cannot send headers). It then sends `event: ready`, and for each buffered scope set `event: data-changed` with `data: {"scopes":[...]}`. When nothing is sent for 20 s (measured on `TimeProvider`) it writes `: keepalive`. Every write is flushed at once; a closed connection ends the loop and disposes the subscription.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-033`](../../../../docs/specs/L2.md#l2-033-real-time-event-stream) | [`L1-011`](../../../../docs/specs/L1.md#l1-011-real-time-ui-updates) | `GET /api/events` is a Server-Sent Events stream for authenticated local UI sessions. It sends a `ready` event at once, then a `data-changed` event with a `scopes` array (`jobs`, `job:<id>`, `peers`, `node`, `factory`) whenever local state changes because of a local request or a mesh event. Events carry only scope names, never job content. Each subscriber has a buffer of 64 events that drops the oldest when full, and the stream sends a `: keepalive` comment every 20 s. |

## Diagrams

### System context

Browser tabs on this computer listen to their own node.

![System context — Real-time event stream](diagrams/c4-context.png)

### Containers

Ledger changes become scope events in the API process.

![Containers — Real-time event stream](diagrams/c4-container.png)

### Components

The hub decouples writers from slow readers.

![Components — Real-time event stream](diagrams/c4-component.png)

### Classes

A subscription owns its channel and leaves the hub when disposed.

![Classes — Real-time event stream](diagrams/class.png)

### A job is created while a tab listens

The POST commits, the ledger raises JobChanged, and the stream writes data-changed.

![A job is created while a tab listens — Real-time event stream](diagrams/sequence.png)

## Notes

- AC1 is verified here for a local change; the peer case is re-run once mesh replication exists (slice 044).
- Scopes `peers`, `node` and `factory` are published by the slices that own those changes.

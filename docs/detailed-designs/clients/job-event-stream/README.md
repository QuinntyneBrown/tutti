# Job event stream for clients

## Overview

A client program that sends a job wants to know when it starts, where it runs and what it produced, without asking again every few seconds. It opens one job's event stream and the node pushes each change as it happens, anywhere in the factory, until the job ends. A web page can do the same with the browser's own `EventSource`, which cannot send headers, so the stream alone also takes the token in its address.

- **event stream** — `GET /api/jobs/{id}/events` with `Accept: text/event-stream`: Server-Sent Events for one job, for the client that sent it or the owner's session
- **status event** — `event: status`, data `{ jobId, status, node, computer, attempt, waiting?, result?, reason? }`; `result` only on the final one
- **end** — `event: end` after the final status event; then the node closes the response
- **event id** — `<ledger time>-<output lines>-<waiting>`: the HLC timestamp of the last ledger event the stream has reflected, the number of output lines sent (0 until [109](../../../issues/109-live-output-on-stream.md)), and which `waiting` reason the client last saw (0 for none); its place for resuming ([110](../../../issues/110-resume-dropped-stream.md))
- **lease** — one of a token's at most 20 open streams

## Description

- **Route (`JobEndpoints`)** — `GET /api/jobs/{id}/events` keeps answering the JSON history (L2-053) unless the request is a stream request: `GET` with `Accept` naming `text/event-stream` (`JobEndpoints.IsStreamRequest`). A client sees only its own jobs, so another's, the owner's or an unknown job answers `404` (AC4). The route sets `Content-Type: text/event-stream` and `Cache-Control: no-store` (AC3). Tutti adds no WebSocket middleware, so an upgrade request is answered as an ordinary request, never `101` (AC5).
- **`JobEventStream`** (`backend/src/Tutti.Node/Api/JobEventStream.cs`) — sends the job's current state at once (AC1), then waits on the `RealtimeHub` for `job:<id>`, `peers` and `node`, which `LedgerChangeFeed` and the settings publish for local and replicated changes alike. On each, it folds the job's ledger events after its place with `JobReducer.Reduce` and sends a status event for every change in status, computer or attempt, so a job that runs and finishes between two wakes still shows `Running`. It then compares the current state, with `waiting` from `UnrunnableJobs` (L2-069), and sends it when it differs. After a terminal status it sends `end` and returns. After 20 s without events it writes `: keepalive` (`TimeProvider`, so tests move fake time). The computer is named from this node's settings or the peer table.
- **Token in the address (`ClientAuthentication`)** — when a request has no `Authorization` header but has `?access_token=`, the token is taken from there for a stream request to a job's events route only. On any other route the parameter answers `401` "Put the token in the Authorization header" (AC2). The address is logged as `/api/jobs/<id>/events?access_token=[REDACTED]` (`JobEventStream.LoggedAddress`), and the `Redactor` also masks `tutti_` tokens in any log line (AC8).
- **`ClientStreams`** (`backend/src/Tutti.Node/Clients/ClientStreams.cs`) — counts each token's open streams. A 21st answers `429` "Too many open streams" (AC6); a stream that ends gives its place back. `DELETE /api/client-tokens/{id}` calls `CloseAll`, which cancels each lease, so the stream's loop stops and the response ends within 1 s (AC7). The owner's session holds no lease.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-070`](../../../specs/L2.md#l2-070-job-event-stream-for-clients) | [`L1-022`](../../../specs/L1.md#l1-022-live-updates-for-clients) | A job's Server-Sent Events stream for its client or the owner: the current status at once, each change within 1 s, the final status with the result, `end`; ids and keep-alives; no WebSocket; `?access_token=` on streams only, redacted in logs; at most 20 streams per token, closed on revoke. |
| [`L2-053`](../../../specs/L2.md#l2-053-structured-logs-and-job-audit) | [`L1-017`](../../../specs/L1.md#l1-017-observability) | Without `Accept: text/event-stream` the route still returns the JSON history. |

## Diagrams

### System context

A command-line client or a web page follows its job on the computer it sent it to; the job may run on another.

![System context — Job event stream for clients](diagrams/c4-context.png)

### Class structure

The route picks history or stream; the stream reads the ledger and listens to the hub.

![Class structure — Job event stream for clients](diagrams/class.png)

### Follow a job to its result

From `Queued` to `end`, with the job running on a peer.

![Follow a job to its result — Job event stream for clients](diagrams/sequence.png)

## Notes

- The final status event's `result` is the job's `JobResult` (L2-065), with `output` in the job's format; a job that ended with no result carries an empty one, so the client always finds `result`.
- `attempt` is the attempt the job is on: `attemptCount + 1`, or for a failed job the attempt that failed.
- The owner's app keeps its own streams (`/api/events`, `/api/jobs/{id}/output`); this route serves programs.
- No UI changes: steps 3–5 of the definition of done do not apply.

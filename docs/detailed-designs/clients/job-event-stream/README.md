# Job event stream for clients

## Overview

A client program that sends a job wants to know when it starts, where it runs and what it produced, without asking again every few seconds. It opens one job's event stream and the node pushes each change as it happens, anywhere in the factory, until the job ends. A web page can do the same with the browser's own `EventSource`, which cannot send headers, so the stream alone also takes the token in its address.

- **event stream** — `GET /api/jobs/{id}/events` with `Accept: text/event-stream`: Server-Sent Events for one job, for the client that sent it or the owner's session
- **status event** — `event: status`, data `{ jobId, status, node, computer, attempt, waiting?, result?, reason? }`; `result` only on the final one
- **output event** — `event: output`, data `{ line, at }`: one line the agent wrote, redacted (L2-048), in order (L2-071)
- **end** — `event: end` after the final status event, which always follows the run's last output line; then the node closes the response
- **event id** — `<ledger time>-<output lines>-<waiting>`: the HLC timestamp of the last ledger event the stream has reflected, the number of output lines sent, and which `waiting` reason the client last saw (0 for none); its place for resuming (L2-072)
- **reset** — `event: reset`, sent first when a client resumes from a place the stream cannot find; the whole stream follows from the start
- **lease** — one of a token's at most 20 open streams

## Description

- **Route (`JobEndpoints`)** — `GET /api/jobs/{id}/events` keeps answering the JSON history (L2-053) unless the request is a stream request: `GET` with `Accept` naming `text/event-stream` (`JobEndpoints.IsStreamRequest`). A client sees only its own jobs, so another's, the owner's or an unknown job answers `404` (AC4). The route sets `Content-Type: text/event-stream` and `Cache-Control: no-store` (AC3). Tutti adds no WebSocket middleware, so an upgrade request is answered as an ordinary request, never `101` (AC5).
- **`JobEventStream`** (`backend/src/Tutti.Node/Api/JobEventStream.cs`) — sends the job's current state at once (AC1), then waits on the `RealtimeHub` for `job:<id>`, `peers` and `node`, which `LedgerChangeFeed` and the settings publish for local and replicated changes alike. On each, it folds the job's ledger events after its place with `JobReducer.Reduce` and sends a status event for every change in status, computer or attempt, so a job that runs and finishes between two wakes still shows `Running`. It then compares the current state, with `waiting` from `UnrunnableJobs` (L2-069), and sends it when it differs. After a terminal status it sends `end` and returns. After 20 s without events it writes `: keepalive` (`TimeProvider`, so tests move fake time). The computer is named from this node's settings or the peer table.
- **Output pump** (slice 109, inside `JobEventStream`) — a background reader per stream that puts the job's lines on a channel the stream's loop also waits on. It reads this computer's `OutputLog` while the run is here (the snapshot, then live lines), or relays the run from the peer that has it with `RemoteOutputClient`, as `GET /api/jobs/{id}/output` does (L2-038). Otherwise it reads the lines recorded here. While the job is `Running` but its output has not started here and its peer has not answered, it looks again every 50 ms, so the first lines are not missed. It skips the lines already sent, so a stream opened before the run, or a second attempt on the same computer, continues where it was. When the stream sees a terminal status it drains the pump (up to 3 s of real time) before the final status. A late subscriber therefore gets the lines already written first, then each new one (AC4), and a finished job gives its lines, then its result and `end`. `?include=status` starts no pump (AC3). Lines are redacted where they are written, here or on the peer (AC2).
- **Resume** (slice 110, inside `JobEventStream`) — every stream opens with `retry: 2000`. A client that comes back sends its last id in `Last-Event-ID`, which `EventSource` does by itself, or as `?lastEventId=` (`ResumeFrom`). `Parse` reads the three parts. The place is found when its ledger time lies between the job's first and last event, its waiting index names a reason, and its line count is no more than the lines recorded here (`Recorded`, unknown and so trusted when the run's output is on a peer). The stream then folds the events up to that time to learn what the client last saw: the status, computer, attempt and `waiting` reason it shows. From there the usual path sends each change after the place, and the pump skips the lines already sent. A client that comes back while the job is running gets the missed status change and lines in order, then live events (AC1). If the job finished meanwhile, it gets the remaining lines, the final status and `end` (AC2), and if its place was already the final status it gets `end` alone. Any other id, such as `garbage`, an id with a time outside the job's ledger, or one past the recorded output, gets `reset` and then the whole stream (AC3). The pump also reads a finished job's lines from the peer that ran it, which keeps them when its run was elsewhere (`RanOn`).
- **Token in the address (`ClientAuthentication`)** — when a request has no `Authorization` header but has `?access_token=`, the token is taken from there for a stream request to a job's events route only. On any other route the parameter answers `401` "Put the token in the Authorization header" (AC2). The address is logged as `/api/jobs/<id>/events?access_token=[REDACTED]` (`JobEventStream.LoggedAddress`), and the `Redactor` also masks `tutti_` tokens in any log line (AC8).
- **`ClientStreams`** (`backend/src/Tutti.Node/Clients/ClientStreams.cs`) — counts each token's open streams. A 21st answers `429` "Too many open streams" (AC6); a stream that ends gives its place back. `DELETE /api/client-tokens/{id}` calls `CloseAll`, which cancels each lease, so the stream's loop stops and the response ends within 1 s (AC7). The owner's session holds no lease.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-070`](../../../specs/L2.md#l2-070-job-event-stream-for-clients) | [`L1-022`](../../../specs/L1.md#l1-022-live-updates-for-clients) | A job's Server-Sent Events stream for its client or the owner: the current status at once, each change within 1 s, the final status with the result, `end`; ids and keep-alives; no WebSocket; `?access_token=` on streams only, redacted in logs; at most 20 streams per token, closed on revoke. |
| [`L2-071`](../../../specs/L2.md#l2-071-live-output-on-the-job-event-stream) | [`L1-022`](../../../specs/L1.md#l1-022-live-updates-for-clients) | `output` events `{ line, at }`, redacted and in order, from this computer or relayed from a peer, within 2 s; the lines already written first; `?include=status` leaves them out. |
| [`L2-072`](../../../specs/L2.md#l2-072-resume-a-stream-without-missing-events) | [`L1-022`](../../../specs/L1.md#l1-022-live-updates-for-clients) | Ids that mark a place among status changes and output lines; `Last-Event-ID` or `?lastEventId=` replays everything after it exactly once, `end` if the job finished; `retry: 2000`; `reset` when the place is gone; a browser `EventSource` dropped mid-job gets every line once. |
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

### Live output from the computer that runs the job

The pump relays the peer's lines; the final status waits for the last of them.

![Live output from the computer that runs the job — Job event stream for clients](diagrams/sequence-output.png)

### Resume after a dropped connection

The browser reconnects by itself with its last id. The stream takes up that place and replays what the client missed.

![Resume after a dropped connection — Job event stream for clients](diagrams/sequence-resume.png)

## Notes

- The final status event's `result` is the job's `JobResult` (L2-065), with `output` in the job's format; a job that ended with no result carries an empty one, so the client always finds `result`.
- `attempt` is the attempt the job is on: `attemptCount + 1`, or for a failed job the attempt that failed.
- The owner's app keeps its own streams (`/api/events`, `/api/jobs/{id}/output`); this route serves programs.
- No UI changes: steps 3–5 of the definition of done do not apply.
- A place keeps only the `waiting` reason, not its message. A client that resumes while the reason is the same is not sent the message again, even if the message changed while it was away.
- Line counts are per computer's output log. If a later attempt runs on another computer, its lines are counted from that computer's log, so a stream that spans the move may skip or repeat lines. The log's trim at 10 MB (L2-038) shifts the count in the same way.
- The browser test (`JobEventStreamBrowserTests`) serves the node on a free loopback port (`TestNode.OnRealPort`). It drives headless Chromium through the frontend's Playwright (`backend/tests/Tutti.Acceptance/Browser/event-source.mjs`), so it needs `npm install` in `frontend`.

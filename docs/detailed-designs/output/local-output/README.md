# Output log and local output stream

## Overview

People follow a job by reading what its agent prints. The node already records each redacted output line in a file; this design keeps that file bounded, deletes it after a week, and streams new lines to the job detail drawer as they are written, so the output panel updates within 2 s without polling. It covers jobs running on this computer; output from peers arrives over chunked transfers in slice 063.

- **output log** — `<data>/output/<jobId>.log`, one line per output line: an ISO-8601 UTC time, a tab, and the redacted text
- **cap** — 10 MiB per log (L2-019 AC2); past it the oldest lines are dropped
- **truncation marker** — a first line with the text `Output truncated`, written when lines were dropped
- **active run** — the time between the worker's `Begin` and `End` for a job; only an active run has live subscribers

## Description

- **`OutputLog`** (`backend/src/Tutti.Node/Worker/OutputLog.cs`) — one lock guards every file and subscriber list.
  - `Begin(jobId)` marks a run active; `End(jobId)` completes every subscriber's channel and forgets the run. The worker calls `Begin` before `JobStarted` and `End` in its `finally`, so a subscriber never waits on a run that has stopped.
  - `Append(jobId, text)` writes the line with the `TimeProvider` time, then hands it to each subscriber's unbounded channel. When the file passes `MaxBytes` it is rewritten with the truncation marker followed by the newest lines that fit in 9 MiB, so trimming happens about once per MiB of new output rather than on every line.
  - `Subscribe(jobId)` returns the lines recorded so far and, when the run is active, a channel of the lines that follow. Both are taken under the lock, so no line is missed or sent twice.
  - `Read(jobId)` returns the recorded lines; `Sweep(now)` deletes logs whose last write is older than `Retention` (7 days) and that belong to no active run.
- **`OutputJanitor`** — a background service that calls `Sweep` at start-up and every hour.
- **`GET /api/jobs/{id}/output`** — `404` for an unknown job. With `Accept: text/event-stream` (and a valid session, as for `/api/events`) it is a Server-Sent Events stream:
  - `event: snapshot` with `{ "lines": [{ "at", "text" }] }` — every recorded line; the client replaces what it shows, so a reconnect never duplicates lines;
  - `event: output` with `{ "lines": [...] }` — lines written since, batched as they are read from the channel;
  - `event: end` — the run finished (or was not active on this node); the server closes the stream;
  - a `: keepalive` comment every 20 s.
  Without that `Accept` header it returns the texts as `text/plain`, one per line, for scripts and tests.
- **`JobDetailStore`** (`frontend/projects/tutti/src/app/core/job-detail-store.ts`) — after the job loads, it opens an `EventSource` on the output URL (through the `EVENT_SOURCE` token, so tests use a fake). `snapshot` replaces the lines, `output` appends, `end` closes the source. When the `job:<id>` scope changes and the job is `Running` with its stream ended, it opens the stream again. This replaces the 2 s polling from slice 026.
- **`JobDetail`** — maps each line to the `@tutti/components` output log with its clock time (`HH:MM:SS`); the marker line has the `strong` tone. The `OutputLog` component already follows new lines at the bottom and shows **Jump to latest** when the user has scrolled up (L2-038 AC2).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-019`](../../../../docs/specs/L2.md#l2-019-ledger-retention) | [`L1-005`](../../../../docs/specs/L1.md#l1-005-replicated-job-ledger) | Output logs are kept for 7 days and at most 10 MiB per job. AC2: past 10 MiB the oldest output is dropped and the log starts with an "Output truncated" marker. |
| [`L2-038`](../../../../docs/specs/L2.md#l2-038-job-detail-drawer) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The drawer's live output panel is streamed through `GET /api/jobs/{id}/output`. AC1: new lines appear within 2 s. AC2: scrolled up, the panel stays put and **Jump to latest** appears. Implemented here for jobs on this computer. |

## Diagrams

### Components

The worker writes through `OutputLog`; the endpoint subscribes to it and the drawer reads the stream.

![Components — Output log and local output stream](diagrams/c4-component.png)

### Class structure

`OutputLog` owns the files and the live subscribers; everything else talks to it.

![Class structure — Output log and local output stream](diagrams/class.png)

### Stream a running job's output

The snapshot and the live channel are taken together, then lines flow until the run ends.

![Stream a running job's output — Output log and local output stream](diagrams/sequence-stream.png)

### Cap a log at 10 MiB

Trimming to 9 MiB leaves room, so the file is rewritten about once per MiB of output.

![Cap a log at 10 MiB — Output log and local output stream](diagrams/sequence-truncate.png)

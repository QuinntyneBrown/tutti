# Structured logs

## Overview

Each node writes its logs as JSON, one object per line, in its data folder, so an operator can follow one job's whole story by filtering on its ID. Every line carries the node's ID. Lines about a job carry the job's ID, and lines about a peer carry the peer's ID. A file covers one UTC day and is deleted after 14 days. The same lines go to the console when it is redirected, as under a service manager, so the systemd journal or launchd log holds the same structured data.

- **log line**: one JSON object holding `timestamp`, `level`, `category`, `message`, `nodeId`, `jobId`, `peerId`, `eventId`, `exception` and `properties`
- **job scope**: a logging scope holding `JobId`, opened for the life of a run, so every line written during the run carries it

## Description

- **`JsonLogProvider`** (`backend/src/Tutti.Node/Observability/JsonLogProvider.cs`), an `ILoggerProvider` registered in `NodeApp`:
  - **Fields**:
    - `timestamp` is ISO 8601 in UTC, read from the injected `TimeProvider`. `level` and `category` come from the logger.
    - `message` is the formatted message.
    - `nodeId` comes from `CurrentNode`. It is present once storage has loaded the identity, so the first few start-up lines have none.
    - Values named `JobId`, `PeerId` or `Peer` in the message template or in a scope go to the top-level `jobId` and `peerId` fields. The other values go under `properties`, with numbers and booleans kept as JSON types.
  - **Files**: `<data>/logs/tutti-yyyyMMdd.jsonl`, opened for append and shared, so readers can tail them.
    - On the first line of a new UTC day it rolls to the next file and deletes files whose date is more than `RetentionDays` (14) before today.
    - An I/O error drops that line and retries on the next one. A full disk never stops the node.
  - **Console**: `Tutti:Logging:Console`.
    - `auto` (the default) means JSON when stdout is redirected, otherwise the usual text console.
    - With JSON, the default console provider is removed, so each line is printed once.
    - The test host sets `text`. The JSON file is still written there.
  - **Redaction**: the provider sits behind `RedactingLoggerFactory` (slice 017). The message, the string values and the exception text it receives are already masked (L2-052).
- **Job story** (`JobWorker`):
  - "Job {JobId}: claimed by this node (attempt N)" when the claim wins.
  - "starting agent …" when the run starts.
  - "agent exited with code N" when the agent exits.
  - "Job {JobId}: succeeded/failed with exit code N" when it completes.
  - `RunAsync` opens the job scope. Every line written during the run carries `jobId`, including "Could not record a heartbeat for job …". The heartbeat loop runs inside the scope, which flows through `async`.
  - Lease expiry, requeue and stop lines already name `{JobId}`.
- **Settings** (`Tutti:Logging`): `File` (default `true`), `Console` (`auto`, `json` or `text`), `RetentionDays` (default 14).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-053`](../../../specs/L2.md#l2-053-structured-logs-and-job-audit) | [`L1-017`](../../../specs/L1.md#l1-017-observability) | Structured JSON logs, rolling daily and kept 14 days, with timestamp, level, category, node ID and, where relevant, job ID and peer ID. AC1: filtering by a job's ID finds its claim, start, heartbeat failures, completion and the agent's exit code. |

## Diagrams

### System context

The node writes to its data folder and, under a service manager, to that manager's journal.

![System context — Structured logs](diagrams/c4-context.png)

### Components

Lines pass through redaction before the JSON provider sees them.

![Components — Structured logs](diagrams/c4-component.png)

### Structure

One provider and its options; the node ID comes from storage.

![Structure — Structured logs](diagrams/class.png)

### A job's story in the logs

Claim and completion lines name the job; the scope stamps every line in between.

![A job's story in the logs — Structured logs](diagrams/sequence-job-story.png)

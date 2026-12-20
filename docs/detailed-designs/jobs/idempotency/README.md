# One idempotency key, one job

## Overview

A client program that loses the answer to `POST /api/jobs` sends the request again. With an `Idempotency-Key` header, the node that took the first request answers the repeat with the same job instead of making a second one, for 24 hours and whatever the job's status. Every computer shows the key and each time it arrived, so the owner can see that a job came twice.

- **idempotency key** — the `Idempotency-Key` header: 1–128 characters from `A-Z`, `a-z`, `0-9`, `.`, `_`, `:` and `-`
- **key record** — a row of `idempotency_keys`: the client, the key, a SHA-256 hash of the request body, the job and when the key first arrived
- **replay** — a repeat with the same key and body, answered with the first job and `Idempotency-Replayed: true`
- **arrival** — a time the key reached a node: the job's creation, then one `JobKeyReceived` event per replay

## Description

- **Header (`JobEndpoints`, `POST /api/jobs`)** — only a client token's request uses the key; the UI session's is ignored (out of scope). A key that is too long or has another character answers `400` with the error keyed `Idempotency-Key` and code `idempotency-key-invalid` (AC6), before the body is read. The body hash is SHA-256 over the body's raw JSON text (`JsonElement.GetRawText()`), so the same bytes give the same hash.
- **`IdempotencyKeys`** (`backend/src/Tutti.Node/Jobs/IdempotencyKeys.cs`) — the `idempotency_keys` table (migration: `client_id`, `key`, `body_hash`, `job_id`, `created_at`; primary key `(client_id, key)`), with `Find(client, key)` and `Remember(client, key, hash, job)`. A row older than 24 h counts as absent; `Remember` deletes expired rows as it writes, so the table is swept as keys arrive. Times come from the node's `TimeProvider`. Rows live in the node's database, so a restart keeps them (AC5); keys of two clients never meet because the client is part of the primary key (AC4).
- **`JobSubmission.Submit`** — takes an optional `IdempotencyRequest(client, key, bodyHash)` and does everything under the lock that already serialises submissions and deduplication (L2-021), so 10 requests sent at once make one job (AC2):
  - a live record with another hash refuses with `idempotency-key-reused`, answered as `422` (AC3);
  - a live record with the same hash records `JobKeyReceived` on its job and returns it as deduplicated and replayed (AC1), whatever its status;
  - otherwise the draft goes on as before (an active duplicate is returned, or `JobCreated` is written with `IdempotencyKey`), and the key is remembered for the job it got.
- **Ledger** — `JobCreated` gains `IdempotencyKey`; the new `JobKeyReceived` event records a replay. `JobState` keeps `IdempotencyKey` and `ReceivedAt`, the arrival times (creation first), so every computer shows the same (AC7). `JobSummary` gains `received`, the number of arrivals, left out when it is one.
- **Answer** — a replay answers `202` with `{ jobId, status, deduplicated: true }`, the job's current status, and the header `Idempotency-Replayed: true`.
- **UI** — the Jobs row shows `tutti-job-list`'s `sent n×` tag (`JobRow.sentTimes`) after the title. The job's page shows the **Key** fact after Sent by: the key in mono and, when it arrived more than once, "Received 2× at 14:06:41 and 14:06:45 · one job"; it leads with the info message "Sent 2 times, kept as one job. <client> sent it again with the same key, so Tutti answered both requests with this job instead of running it twice." History lists each `JobKeyReceived` as "Sent again by <client> with the same key".

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-068`](../../../specs/L2.md#l2-068-one-idempotency-key-one-job) | [`L1-021`](../../../specs/L1.md) | A client's `Idempotency-Key` returns the first job for 24 h whatever its status, `422 idempotency-key-reused` for another body, never clashes across clients, survives a restart, and is shown with its arrivals on every computer. |
| [`L2-021`](../../../specs/L2.md#l2-021-deduplicate-active-jobs) | [`L1-006`](../../../specs/L1.md) | Keys are checked under the same lock as deduplication, which still applies to drafts without a key. |

## Diagrams

### System context

A client sends the same request twice; the node that took it answers both with one job.

![System context — One idempotency key, one job](diagrams/c4-context.png)

### Class structure

The key record lives in the node's database; the arrivals travel in the ledger.

![Class structure — One idempotency key, one job](diagrams/class.png)

### A repeat with the same key

Checked and recorded under the submission lock, so requests sent at once make one job.

![A repeat with the same key — One idempotency key, one job](diagrams/sequence.png)

## Notes

- Unlike `dedupKey` (L2-021), which only finds active jobs, a key returns its job whatever its status, for 24 h.
- A key is kept by the node that took the request. A client that sends its repeat to another computer gets a new job there; clients talk to one computer (L2-060).
- Mocks: `docs/mocks/pages/job/sent-twice` and the row in `pages/factory/clients`. Design system: `job-list` (sent twice).

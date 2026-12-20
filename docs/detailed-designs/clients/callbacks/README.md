# Signed callbacks and retries

## Overview

A client program that sends a job may not want to keep a stream open until it ends. Instead it gives the job a callback: an address on this computer or the home network, and a secret. When the job succeeds, fails or is cancelled, the computer that took it posts one signed message there, wherever the job ran. The client checks the signature with its secret, so it can trust that the message came from Tutti and was not changed. The secret stays on the computer that took the job. A callback that gets no 2xx is tried again after 30 s, 1 min, 2 min and 4 min, with the same delivery id, so a receiver that was down a moment still hears. Every computer in the factory shows the address, whether the callback was sent, each attempt with its result, and when the next is due, on the job's page and in the Jobs row. After the fifth try, the computer that took the job offers **Send callback again**.

- **callback** — `callback: { url, secret }` in a client's draft (L2-073)
- **callback secret** — 16 to 256 characters the client chooses; kept only in the `callbacks` table of the computer that took the job, never in the ledger, a log or an answer (L2-048)
- **local address** — a loopback, private (RFC 1918), link-local or IPv6 unique-local address, `localhost`, or a `.local` name
- **delivery** — one callback; `Tutti-Delivery` carries its id, the same for every try of it, so the client can drop repeats
- **attempt** — one try: when, the result in words such as "200 OK in 184 ms", the HTTP status, and whether a 2xx came back or anything was sent at all
- **callback state** — `waiting`, `sent`, `retrying` or `failed`
- **retry plan** — 5 tries: at once, then 30 s, 1 min, 2 min and 4 min after the try before (`JobCallback.Delays`); `nextAt` is when the next is due
- **Send callback again** — one more try of a failed callback, asked for by the owner on the computer that took the job (L2-074)

## Description

- **Draft (`JobDraftParser`)** — `callback` is an object with `url` and `secret` and nothing else. `CallbackAddress.Check` takes an `http` or `https` address of at most 2048 characters, without a user name, whose host is a local address. Any other host answers `400` with code `callback-url-not-local` on `callback.url`; a secret outside 16–256 characters is refused on `callback.secret`. The parser returns the callback beside the draft (`DraftValidation.Callback`), never inside it, so the secret cannot reach `JobCreated`. A draft from the owner's session that carries one answers `400` on `callback`, because the app's own jobs have none.
- **Submission (`JobSubmission`)** — stores the secret in `CallbackSecrets` under the new job's id, with a fresh delivery id, before it records `JobCreated` with `CallbackUrl`. The reducer turns that into `JobState.Callback` with state `waiting` and no attempts, so `GET /api/jobs/{id}` and every peer show `callback: { url, state, attempts, maxAttempts }`.
- **`CallbackDispatcher`** (`backend/src/Tutti.Node/Callbacks/CallbackDispatcher.cs`) — a hosted service that listens to `LedgerStore.JobChanged`, for local and replicated changes alike, and at start goes through the jobs in `callbacks`. When a job is finished and its callback is `waiting` or `retrying`, it runs one loop for the job, one at a time per job, and only where the secret is, so only the computer that took the job sends. The loop waits on the node's `TimeProvider` until `nextAt`, if there is one, then tries:
  1. If the job's client token was revoked or deleted, it sends nothing: "Not sent: the client's token was revoked" (AC7).
  2. It resolves the host (`IHostResolver`; an IP address or `localhost` needs no lookup) and checks every address again. A name that is not found, or one with an address outside the home network, gets nothing: "Not sent: invoices.local is at 8.8.8.8, which is not on this computer or the home network" (AC4).
  3. It posts the JSON `{ type, jobId, status, result, occurredAt }`, where `type` is `job.succeeded`, `job.failed` or `job.cancelled`, `result` is the job's `JobResult` with its output (L2-065), and `occurredAt` is when it ended. The headers are `Tutti-Delivery` and `Tutti-Signature: t=<unix seconds>,v1=<hex>`, where `v1` is HMAC-SHA256 of `<t>.<raw body>` under the secret (AC1, AC3).
  4. It records `CallbackAttempted` with the result and the new state: `sent` for a 2xx; `failed` for `410 Gone`, a refusal to send (revoked token, an address outside), a try the owner asked for, or the fifth try; otherwise `retrying`. A name that is not found is tried again, since a receiver may be starting up. It logs each try with the job's id, never the secret; the last failure is a warning: "Callback for job … failed after 5 tries: 500 Internal Server Error".
  5. While the state is `retrying`, the loop goes round again. A pending callback survives a restart because its plan is in the ledger: at start, the loop waits for the same `nextAt`. A wait is armed relative to the clock, so if the clock jumps while it is being armed (a test's clock, or the wall clock being set) it is armed again.
- **`HttpCallbackTransport`** (`backend/src/Tutti.Node/Adapters/CallbackAdapters.cs`) — the `ICallbackTransport` adapter. Its `SocketsHttpHandler` connects to the address that was checked, whatever the name resolves to by then, so a name cannot be pointed elsewhere between the check and the request. It follows no redirect (AC6), uses no proxy or cookies, and gives up after 10 s (`Tutti:Callbacks:Timeout`). The results read "200 OK in 184 ms", "302 Found", "503 Service Unavailable", "Connection refused" and "No answer after 10 s". Under test, `RealWorldGuard` lets it post only to loopback, where the test's receiver listens.
- **Ledger** — `CallbackAttempted` applies to a finished job, before the reducer's guard against changes after the end, like `JobKeyReceived`. It replicates, so a peer's job page reads the same (AC8). The reducer appends the attempt and, while `retrying`, sets `nextAt` to the attempt's ledger time plus its delay (`JobCallback.NextAfter`), so every computer shows the same plan. `Manual` marks a try the owner asked for.
- **Send callback again (`POST /api/jobs/{id}/callback/retry`)** — an owner route: a client token gets `403` because it is not in `ClientRoutes.Allowed`. `404` for an unknown job; `409` when the job has no callback, when this computer did not take it (no secret here), when the callback has not failed, or while a try is under way. Otherwise `CallbackDispatcher.SendAgainAsync` makes one manual try, at once, and the route answers the job with the new attempt.
- **Jobs row** — `JobSummary.CallbackState` carries the state to `GET /api/jobs`; the row follows its note with "callback retrying" (warning colour) or "callback failed" (Signal ink), as Magic Patterns' JobRow `followUp`. The history reads "Callback sent · 200 OK in 184 ms", "Callback failed · 503 Service Unavailable" or "Callback not sent · <why>".
- **Job page (`tutti-callback-status`)** — Magic Patterns' Job Detail `CallbackSection`, between the output and the Output schema. A client job without a callback reads "<client> didn't ask for a callback."; an app job reads "Jobs queued in the Tutti app have no callback." With a callback, it shows `POST <url>`, the state (**Not sent yet**, **Sent**, **Retrying**, **Failed**), "Sent when the job finishes." while it waits, a danger message when it failed ("Tutti tried once and stopped" or "Tutti didn't send it"), and each attempt with its time and result. Each row counts "n of 5", except a try made with Send callback again. While retrying it reads **Retrying** with a clock and "<client> hasn't confirmed yet. Attempt 3 of 5 in 40 s." (`nextAt` against the page's clock). When it failed on the computer that took the job (`createdBy` is this node), **Send callback again** sits under the danger message; it reads "Sending…", as does the state, while it sends, and a 2xx shows "Callback sent. <client> confirmed it at 14:20:03."

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-073`](../../../specs/L2.md#l2-073-signed-callbacks) | [`L1-022`](../../../specs/L1.md#l1-022-live-updates-for-clients) | `callback: { url, secret }` to a local address; the secret only on the computer that took the job; a signed `POST` of `{ type, jobId, status, result, occurredAt }` with `Tutti-Delivery` and `Tutti-Signature` when the job ends; the address checked again after resolving; no redirects; 10 s; none for a revoked client; `callback: { url, state, attempts }`; the Callback section. |
| [`L2-074`](../../../specs/L2.md#l2-074-callback-retries) | [`L1-022`](../../../specs/L1.md#l1-022-live-updates-for-clients) | No 2xx in 10 s: tries after 30 s, 1 min, 2 min and 4 min with the same `Tutti-Delivery` and a fresh signature; `410 Gone` stops them; the plan survives a restart; `failed` with the last error and a warning in the log after the fifth; **Retrying** and the next attempt, "callback retrying" / "callback failed" in the Jobs row; **Send callback again** on the computer that took the job, `POST /api/jobs/{id}/callback/retry`, owner only. |
| [`L2-048`](../../../specs/L2.md#l2-048-secrets-and-credentials-stay-local) | [`L1-014`](../../../specs/L1.md#l1-014-security) | The callback secret never leaves the computer that took the job, and is never logged or answered. |

## Diagrams

### System context

The client sends the job to one computer; another may run it. The computer that took the job calls the client back.

![System context — Signed callbacks](diagrams/c4-context.png)

### Class structure

![Class structure — Signed callbacks](diagrams/class.png)

### A job ends on a peer, and the computer that took it calls back

![A job ends on a peer — Signed callbacks](diagrams/sequence.png)

### A receiver that is down: retries, and Send callback again

![Retries and Send callback again — Signed callbacks](diagrams/sequence-retry.png)

## Notes

- A redirect is not a 2xx, so it is tried again like any other answer, and never followed.
- Only the computer that took the job can send again: it alone holds the secret. On other computers the failure message shows without the button.
- The node keeps no separate queue of pending callbacks: the ledger already holds each attempt and the plan, and `callbacks` holds the secret, both in the node's database.
- A job that is deduplicated (L2-021) or answered from an Idempotency-Key (L2-068) keeps the callback it was created with; the new request's callback is not stored.
- A retry of a finished job from the app (L2-030) is the app's own job, so it has no callback.
- The secret is kept as the client sent it: the node must sign with it, so it cannot keep only a hash. It is in the node's own database, in the user's data folder, which no peer reads.

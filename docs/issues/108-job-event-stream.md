# 108 — Follow a job on a live event stream

**Status:** Completed · **Type:** Slice · **Journey:** J20 · **Effort:** 2.5 days

Epic: [107 — Live updates for clients](107-epic-live-updates.md)

## Goal

A client follows one of its jobs live over Server-Sent Events, from its first status to its result, with its token in the header or, for a browser, in the stream's address.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-070](../specs/L2.md#l2-070-job-event-stream-for-clients) — Job event stream for clients (AC1-AC8)
- [L2-053](../specs/L2.md#l2-053-structured-logs-and-job-audit) — Structured logs and job audit: without `Accept: text/event-stream`, the route still returns the JSON history

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/job-event-stream/README.md`

## Depends on

- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)
- [097 — Rename and revoke client tokens](097-rename-and-revoke-client-tokens.md)
- [102 — Choose a job's output format and read its output](102-output-format-and-read-output.md)
- [021 — Real-time event stream](021-realtime-event-stream.md)

## Scope

- Content negotiation on `GET /api/jobs/{id}/events`: `status` and `end` events, keep-alive comments and event IDs.
- `?access_token=` accepted on stream requests only, and redacted from logs.
- At most 20 open streams per token; a revoked token's streams close.
- Status changes from the ledger, local or replicated, sent within 1 s.

## Out of scope

- Output lines: [109](109-live-output-on-stream.md). Resume: [110](110-resume-dropped-stream.md).
- Browsers on other origins: [117](117-cors-per-client-token.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-070 AC1**: Given "Invoice bot" sent a `Queued` job, when it opens the stream with its token in the header, then it receives a `status` event (`Queued`) at once, a `status` event (`Running` on <computer>) within 1 s of the claim, a final `status` event with `result.output`, then `end`, and the response closes.
- **L2-070 AC2**: Given the token in the address as `?access_token=<token>` instead of the header, when the stream is opened, then it works the same; given `?access_token=<token>` on `GET /api/jobs`, which is not a stream, then the response is `401`.
- **L2-070 AC3**: Given an open stream with no changes, when 20 s pass, then a `: keepalive` comment arrives; and the response has `Content-Type: text/event-stream` and `Cache-Control: no-store`.
- **L2-070 AC4**: Given a job the client did not send, when it opens that job's stream, then the response is `404`.
- **L2-070 AC5**: Given a WebSocket upgrade request to the stream's address, when it is sent, then the response is not `101 Switching Protocols`.
- **L2-070 AC6**: Given a token with 20 open streams, when it opens another, then the response is `429`.
- **L2-070 AC7**: Given an open stream, when the owner revokes its token, then the stream closes within 1 s.
- **L2-070 AC8**: Given a stream opened with `?access_token=`, when the logs are searched for the token, then it is not found, and the logged address reads `access_token=[REDACTED]`.
- Regression: L2-053 AC2, `GET /api/jobs/{id}/events` without `Accept: text/event-stream` returns the JSON history.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-070 Implemented, with the status event's fields, the id's form and the `401` for a token in another route's address
- [x] 2. Journeys updated at start — J20 stays 13 days; 19% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written — [clients/job-event-stream](../detailed-designs/clients/job-event-stream/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `JobEventStreamTests.cs` (12 on one computer, 1 with the job running on a peer) failed first because the route only gave the JSON history; the L2-053 history stays covered
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Test by hand: `curl -N -H "Accept: text/event-stream" -H "Authorization: Bearer $TUTTI_TOKEN" http://localhost:7700/api/jobs/<id>/events`.
- Decisions made while building it:
  - The stream folds the job's ledger events after its place, so each change in status, computer or attempt is sent, even when the job runs and finishes between two wakes.
  - The event id is `<ledger time>-<output lines>-<waiting>`, ready for live output (109) and resume (110).
  - The owner's session can follow any job and holds no lease; only tokens count towards the 20.
  - A cancelled keep-alive timer is not a keep-alive, so a revoked stream ends without a stray comment.

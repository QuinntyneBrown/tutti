# 021 — Real-time event stream

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

`GET /api/events` tells connected UIs which scopes changed, within 250 ms, without leaking job content, and with bounded memory per subscriber.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-033](../specs/L2.md#l2-033-real-time-event-stream) — Real-time event stream (AC1-AC5)

## Design

- [Detailed design](../detailed-designs/web-ui/realtime-event-stream/README.md)

## Depends on

- [007 — Protect the local API](007-protect-local-api.md)
- [010 — Ledger events and deterministic job state](010-ledger-events-and-job-state.md)

## Scope

- `IRealtimeNotifier` with per-subscriber bounded channel (64 newest).
- `ready`, `data-changed` with scopes, 20 s keep-alive, `401` without a session.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-033 AC1 (local change; peer change is re-run in slice 044), AC2-AC5.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- `EventSource` cannot send headers, so the stream accepts a session when the CSRF cookie is the HMAC of the session cookie (`LocalSession.HasValidSession`); an old session from before a node restart gets `401` and the UI reloads `/api/session`.
- `FakeRealtimeNotifier` now forwards to the real hub so the stream can be tested while the seam stays faked.

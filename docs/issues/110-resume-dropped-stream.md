# 110 — Resume a dropped stream without missing events

**Status:** Open · **Type:** Slice · **Journey:** J20 · **Effort:** 2.5 days

Epic: [107 — Live updates for clients](107-epic-live-updates.md)

## Goal

A client that loses its connection reconnects with its last event ID, and receives everything it missed exactly once.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-072](../specs/L2.md#l2-072-resume-a-stream-without-missing-events) — Resume a stream without missing events (AC1-AC4)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/job-event-stream/README.md` (event IDs and resume)

## Depends on

- [109 — Live output on the job's event stream](109-live-output-on-stream.md)

## Scope

- Event IDs that mark a place among both the job's status changes and its output lines; `Last-Event-ID` and `?lastEventId=`.
- Replay from that place, then live events; `retry: 2000`; a `reset` event when the place is gone.
- A browser test with `EventSource` and a dropped connection, on a page served at the node's own origin so it needs no CORS.

## Out of scope

- One stream for all of a client's jobs.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-072 AC1**: Given a client received events up to id X, and its connection dropped while 50 more lines and one status change happened, when it reconnects with `Last-Event-ID: X`, then it receives exactly those 51 events in order, with no duplicate and no gap.
- **L2-072 AC2**: Given the job finished while the client was away, when it reconnects with its last id, then it receives the missed events, the final `status` event and `end`.
- **L2-072 AC3**: Given `Last-Event-ID: garbage`, when the stream is opened, then its first event is `reset`, followed by the whole stream from the start.
- **L2-072 AC4**: Given a browser `EventSource` whose connection the server drops mid-job, when the browser reconnects by itself, then the page has received every line exactly once.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.

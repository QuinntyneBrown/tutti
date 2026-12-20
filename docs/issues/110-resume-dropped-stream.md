# 110 — Resume a dropped stream without missing events

**Status:** Completed · **Type:** Slice · **Journey:** J20 · **Effort:** 2.5 days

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

- [x] 1. L1/L2 requirements added or updated — L2-072 Implemented; its status notes that an id outside the job's ledger resets and that a final place gets `end` alone
- [x] 2. Journeys updated at start — J20 stays 13 days; 54% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written — [clients/job-event-stream](../detailed-designs/clients/job-event-stream/README.md), with resume and its sequence
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `JobEventStreamResumeTests.cs` (AC1–AC3) failed first for want of `retry`, resume and `reset`; `JobEventStreamBrowserTests.cs` (AC4) drives headless Chromium and fails with resume turned off (lines 1–5 arrive twice)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Decisions made while building it:
  - The stream folds the ledger up to the place's time to learn what the client last saw, then takes the usual path for every change after it.
  - A place is found only when its time lies within the job's ledger and its line count is no more than the lines recorded here. Lines on a peer cannot be counted here, so that count is trusted.
  - The pump now reads a finished job's lines from the peer that ran it, so a resumed or late stream still gets them.
  - Fixed a race from 109: a queued job's stream no longer starts a pump that ends at once and could hide the run's output.
  - The browser test serves the node on a free loopback port and drives Chromium through the frontend's Playwright, at the node's own origin, so it needs no CORS.

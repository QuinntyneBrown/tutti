# 109 — Live output on the job's event stream

**Status:** Completed · **Type:** Slice · **Journey:** J20 · **Effort:** 2 days

Epic: [107 — Live updates for clients](107-epic-live-updates.md)

## Goal

A job's event stream also carries the agent's output, line by line, wherever the agent runs.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-071](../specs/L2.md#l2-071-live-output-on-the-job-event-stream) — Live output on the job event stream (AC1-AC4)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/job-event-stream/README.md` (output)

## Depends on

- [108 — Follow a job on a live event stream](108-job-event-stream.md)
- [062 — Output log and local output stream](062-output-log-and-local-stream.md)
- [063 — Stream output from remote computers](063-remote-output-stream.md)

## Scope

- `output` events from the local output log, or relayed from the peer that runs the job (`SubscribeOutput`), in order with the status events.
- The lines already written come first for a late subscriber; `?include=status` leaves the output out.

## Out of scope

- Resume: [110](110-resume-dropped-stream.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-071 AC1**: Given a job running on a peer whose agent prints a line every 100 ms, when the client follows its stream, then each line arrives as an `output` event within 2 s, in order, with none missing.
- **L2-071 AC2**: Given an agent prints the value of `GITHUB_TOKEN`, when that line arrives on the stream, then it reads `[REDACTED]`.
- **L2-071 AC3**: Given `?include=status`, when the stream is followed, then `status` events arrive and no `output` event does.
- **L2-071 AC4**: Given the agent has printed 300 lines, when the client opens the stream, then it first receives those 300 lines, then each new one.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-071 Implemented; its status notes the final status follows the last line
- [x] 2. Journeys updated at start — J20 stays 13 days; 35% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written — [clients/job-event-stream](../detailed-designs/clients/job-event-stream/README.md), with the output pump and its sequence
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `JobEventStreamOutputTests.cs` (5 on one computer, 1 with the run on a peer) failed first for want of `output` events; the 108 tests now skip output lines
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Decisions made while building it:
  - A per-stream output pump reads this computer's output log, or relays the run from its peer as the app's output stream does, and skips the lines already sent.
  - While the job is `Running` but its output has not started yet, the pump looks again every 50 ms; without this a stream that saw `Running` before the worker opened the log missed the run (seen once in seven runs).
  - The final status waits up to 3 s of real time for the run's last lines.

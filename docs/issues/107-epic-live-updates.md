# 107 — Epic: Live updates for clients

**Status:** Completed · **Type:** Epic · **Journey:** J20 · **Effort:** 13 days

Parent epic: [093 — Epic: Client programs run jobs on Tutti](093-epic-client-programs.md)

## Goal

A client follows a job live over Server-Sent Events, with its token in the header or, for a browser, in the stream's address. The stream carries the job's status and output, and resumes after a dropped connection without missing events. A client can instead give a callback address, and gets a signed callback when the job finishes, fails or is cancelled, tried again until it answers.

Journeys served: J20.

## Builds on

Starts when [094](094-epic-client-tokens.md) and [100](100-epic-client-jobs-api.md) are Completed. Runs in parallel with [113](113-epic-home-network.md) and [118](118-epic-tutti-command.md).

## Slices

Tick a slice when its issue is Completed. Each slice ships on its own and can be tested by a person; work them in this order unless their dependencies allow otherwise.

- [x] [108 — Follow a job on a live event stream](108-job-event-stream.md) — 2.5 days
- [x] [109 — Live output on the job's event stream](109-live-output-on-stream.md) — 2 days
- [x] [110 — Resume a dropped stream without missing events](110-resume-dropped-stream.md) — 2.5 days
- [x] [111 — Signed callbacks when a job finishes, fails or is cancelled](111-signed-callbacks.md) — 3.5 days
- [x] [112 — Retry callbacks until the client answers](112-retry-callbacks.md) — 2.5 days

## Requirements

[L2-070](../specs/L2.md#l2-070-job-event-stream-for-clients), [L2-071](../specs/L2.md#l2-071-live-output-on-the-job-event-stream), [L2-072](../specs/L2.md#l2-072-resume-a-stream-without-missing-events), [L2-073](../specs/L2.md#l2-073-signed-callbacks), [L2-074](../specs/L2.md#l2-074-callback-retries).

## Done when

Every slice above is Completed, its requirements are Implemented in [L2](../specs/L2.md), and the journeys it serves are updated in [journeys.md](../journeys.md).

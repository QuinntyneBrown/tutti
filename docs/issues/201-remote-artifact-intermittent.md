# 201 — Investigate intermittent remote artifact acceptance failure

**Status:** Completed · **Type:** Bug · **Journey:** J25 · **Effort:** 1 day

## Goal

Determine why the concurrent artifact transfer acceptance test intermittently fails in the full suite. Retain the checks for integrity, concurrent downloads, rate limiting and unavailability.

## Requirements

- [L2-046](../specs/L2.md#l2-046-peer-input-hardening) — Peer input hardening
- [L2-097](../specs/L2.md#l2-097-download-artifacts-from-a-job-or-workflow-run) — Download artifacts from a job or workflow run

## Design

- [Detailed design](../detailed-designs/jobs/job-artifacts/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, the change is confined to backend download pacing.
- [x] 4. HTML mocks match the design (UI) — N/A, the change is confined to backend download pacing.
- [x] 5. Design system updated (UI) — N/A, the change is confined to backend download pacing.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

During [187](187-factory-troubleshooting.md) and [200](200-paused-direct-worker.md), the default parallel run on an 18-logical-CPU Mac intermittently reported a failure in `RemoteJobArtifactTests.Another_node_fetches_verified_file_blocks_and_reports_a_missing_producer`. The test passed eight consecutive isolated runs with the same assembly. The quiet full-suite output did not identify the failing assertion. No live artifact corruption was observed.

Capture the full assertion and simulated timings under concurrent suite load. Check whether the failure occurs before transfer, while fetching blocks or after stopping the producer. Verify the fix with repeated full runs at default parallelism.

A default-parallel run with normal console verbosity reproduced the failure after byte equality checks. The receiver counted 87 rate-limit rejections during concurrent downloads. The existing scheduler reserved future request times before observing a reply. Delayed production or processing could bunch the responses together.

A deterministic one-second delay on the first data block reproduced 342 rejected packets before the fix. Each receiver now holds a per-producer permit through the response and allows the packet budget to refill afterwards. The existing rate limits and wire format are unchanged.

Both timing cases passed with byte-for-byte integrity, zero dropped packets and the original missing-producer checks. Two full default-parallel acceptance runs passed all 705 tests, including one inside the full green `npm test` run (180 browser tests).

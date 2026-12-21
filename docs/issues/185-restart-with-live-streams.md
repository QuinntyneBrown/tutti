# 185 — Preserve job retries when restarting with live streams

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 1 day

## Goal

Restart Tutti while people follow jobs. Live views should disconnect promptly so a running job can finish or return to the queue with its remaining attempts intact.

## Requirements

- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Graceful stop
- [L2-033](../specs/L2.md#l2-033-real-time-event-stream), [L2-038](../specs/L2.md#l2-038-job-detail-drawer) and [L2-070](../specs/L2.md#l2-070-job-event-stream-for-clients) — Live updates

## Design

- [Detailed design](../detailed-designs/service/lifecycle/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

During a local upgrade, the node logged its shutdown request and failed to return a running workflow job to the queue before the installer stopped the process. Startup recovery treated the interruption as a lost attempt.

Three real HTTP tests first timed out waiting for the host to stop. The server was waiting for the factory event feed, the job event feed or the live output feed. Each stream now observes the host's stopping signal as well as the reader's connection. Token revocation still closes a client's event stream.

All three cases now requeue a running job without spending a retry. The fourth test finishes a job inside its grace period and retains the result. No stream reports the server stop as job completion. The streaming, recovery and lifecycle checks passed. Four separate macOS SIGTERM trials with all three readers open, a synthetic job and a 300 ms grace period exited with code 0 in 0.35 to 0.41 seconds. Each trial left the job queued with zero retries used.

The full `npm test` run passed with integration tests enabled. Fourteen Windows-specific checks were skipped on macOS.

# 246 — Protect active jobs and preserve interrupted checkouts

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Keep a disconnected observer from interrupting healthy work. Preserve local changes when the same computer retries a job.

## Requirements

- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — lease and heartbeat
- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — isolated workspace

## Design

- [Lease monitor](../detailed-designs/lifecycle/lease/README.md)
- [Workspace retention](../detailed-designs/agents/job-workspace/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns N/A because only worker behaviour changes
- [x] 4. HTML mocks N/A because only worker behaviour changes
- [x] 5. Design system N/A because only worker behaviour changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The ledger for #237 recorded a heartbeat just 1.138 seconds before another peer expired the run. #216 also lost an active attempt during the same interruption.

The new tests reproduced premature requeue, last-attempt failure, missed job announcements and loss of both saved attempts. A separate run reproduced the empty peer table after a network change.

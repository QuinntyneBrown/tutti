# 411 — Locate and reduce delays between claim and agent start

**Status:** Open · **Type:** Slice · **Journey:** J08 · **Effort:** 3 days

## Goal

Start the agent promptly after a claim while preserving the selected revision, prior work and isolation between jobs.

## Requirements

- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace
- [L2-050](../specs/L2.md#l2-050-latency-targets) — Latency targets
- [L2-274](../specs/L2.md#l2-274-go-on-from-the-last-attempt) — Go on from the last attempt

## Design

- [Detailed design](../detailed-designs/agents/job-workspace/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A — backend only)
- [x] 4. HTML mocks match the design (N/A — backend only)
- [x] 5. Design system updated (N/A — backend only)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [410](410-factory-coordination.md). See the [investigation plan](../three-computer-coordination-plan.md).

On 2026-12-29 UTC, de73e1d3 was claimed at 23:26:04 after a quota requeue. JobStarted followed at 23:28:39. The 155 seconds include preparation. The trace does not yet identify the slow operation.

1. Add a reproducible slow phase to a fixture and distinguish agent readiness, checkout, restore, input transfer and process launch in redacted timings.
2. Compare the same revision and input hashes on both operating systems, with cold, warm and interrupted checkouts. Optimize the phase responsible for the measured delay.
3. Assert identical outputs, preserved user changes and no cross-job writes. Retain cold-start numbers and verify the warm start budget from the plan.

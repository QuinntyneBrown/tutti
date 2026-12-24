# 306 — Keep heartbeats cheap on day-long jobs

**Status:** Open · **Type:** Slice · **Journey:** J15 · **Effort:** 2 days

## Goal

A 24-hour job costs the ledger no more per heartbeat than a five-minute one.

## Requirements

- To be added (L2-NNN)
- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — Lease and job heartbeat
- [L2-016](../specs/L2.md#l2-016-ledger-events-and-deterministic-job-state) — Ledger events and deterministic job state
- [L2-019](../specs/L2.md#l2-019-ledger-retention) — Ledger retention

## Design

- [Job state](../detailed-designs/ledger/job-state/README.md) — to be updated
- [Retention](../detailed-designs/ledger/retention/README.md) — to be updated

## Acceptance criteria

1. Given a job with 17,280 heartbeats, when the next one arrives, then its processing time is within 2x of the time at 100 heartbeats. Add the case to `npm run bench`.
2. Storage for heartbeats of a running job is bounded.
3. Lease expiry, late and duplicate heartbeats, anti-entropy and mixed-version factories keep their current behaviour and tests.
4. Restarting with a day-long job in the ledger does not noticeably slow start-up. Record before and after.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, ledger internals only
- [ ] 4. HTML mocks match the design (UI) — N/A, ledger internals only
- [ ] 5. Design system updated (UI) — N/A, ledger internals only
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- By design, `LedgerStore.Project` reads and replays every event of a job whenever one is added. Heartbeats arrive every 5 s and are stored as events, on every node.
- Calculated, not measured: one 24-hour job writes 17,280 heartbeats and replays about 149 million events in total on each node. Compaction applies only to finished jobs past the retention period (30 days by default).
- Measure first. If the bench shows this does not matter at 24 hours and 8 slots, record the numbers and close the issue.

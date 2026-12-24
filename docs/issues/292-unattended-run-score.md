# 292 — Measure how long workflows run without the owner

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Show how much work each run finished between owner interventions, so the 10x target has a baseline and every later slice can be checked against it.

## Requirements

- To be added (L2-NNN)
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Health and metrics](../detailed-designs/observability/health-and-metrics/README.md) — to be updated

## Acceptance criteria

1. Given a finished run, when the owner opens it, then show jobs completed, wall-clock time, agent time, waiting time, interventions and jobs per intervention.
2. Count as an intervention: Continue on a pause that the workflow author did not draw, approving a review hold, retrying or replacing a job, restarting a run, and signing an agent in again. Drawn pauses are listed separately.
3. Given a job ends without success, then record one cause from a fixed list (agent error, usage limit, sign-in, stalled, timed out, interrupted, checkout, output rejected, reported blocker, cancelled). Unknown causes stay `unknown`.
4. Report the same figures over the last 7 and 30 days for this computer, and export them as JSON.
5. Record the baseline from the runs already in the ledger in this issue before slice 293 starts. State what the history cannot show.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- There is no such number today. `NodeMetrics` counts jobs and claim conflicts, and the run page shows statuses only.
- Historic runs carry no intervention events, so part of the baseline will be an estimate. Say so where it is shown.

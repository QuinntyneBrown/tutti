# 292 — Measure how long workflows run without the owner

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Show how much work each run finished between owner interventions, so the 10x target has a baseline and every later slice can be checked against it.

## Requirements

- [L2-269](../specs/L2.md#l2-269-unattended-run-score) — Unattended run score
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Health and metrics](../detailed-designs/observability/health-and-metrics/README.md)

## Acceptance criteria

1. Given a finished run, when the owner opens it, then show jobs completed, wall-clock time, agent time, waiting time, interventions and jobs per intervention.
2. Count as an intervention: Continue on a pause that the workflow author did not draw, approving a review hold, retrying or replacing a job, restarting a run, and signing an agent in again. Drawn pauses are listed separately.
3. Given a job ends without success, then record one cause from a fixed list (agent error, usage limit, sign-in, stalled, timed out, interrupted, checkout, output rejected, reported blocker, cancelled). Unknown causes stay `unknown`.
4. Report the same figures over the last 7 and 30 days for this computer, and export them as JSON.
5. Record the baseline from the runs already in the ledger in this issue before slice 293 starts. State what the history cannot show.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- There is no such number today. `NodeMetrics` counts jobs and claim conflicts, and the run page shows statuses only.
- Historic runs carry no intervention events, so part of the baseline will be an estimate. Say so where it is shown.

## Result

Shipped as [L2-269](../specs/L2.md#l2-269-unattended-run-score). The designs for this and the later slices are the states of [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF) in Magic Patterns; the mocks are in [unattended](../mocks/pages/unattended/default.html).

**Baseline (criterion 5).** This slice was built in a cloud session that can't reach the owner's computer, so the runs in its ledger were not read. After the update, **Workflows** shows them under *Unattended work on this computer*, marked as estimates. What can be stated now:

- The one long run this repository documents is [211](211-rimlight-verification.md): 110 of 111 inputs accepted before the owner cancelled it. Its interventions were not recorded, so no ratio can be given.
- The ledger can still show a retried job. It can't show approvals, sign-ins or restarts made before this version, and compacted jobs have lost all but their last attempt. Old ratios are therefore too high.
- The baseline for the 10x target is measured in [307](307-unattended-soak-test.md) by running the same simulated workload on the code from before 293.

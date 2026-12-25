# 307 — Prove a 24-hour unattended run

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Show with evidence that a long workflow survives a night of faults and that the 10x target is met.

## Requirements

- [L2-284](../specs/L2.md#l2-284-a-long-run-through-faults) — A long run through faults
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md)

## Acceptance criteria

1. A repeatable simulated run of at least 100 jobs uses fake agents and a controlled clock. It injects a crash, a hang, a usage limit, an expired sign-in, a node restart, an upgrade, a network drop, a sleeping peer, a rejected review and a merge conflict.
2. It finishes with no owner action except for faults that need one, such as signing in. No accepted work is lost or repeated.
3. Run the same fault script against the commit before slice 293. Report jobs per intervention for both. **The target is at least 10x.**
4. Then complete one real 24-hour run on the Mac and at least one other computer with a trusted repository. Record the run link, score, interventions and published commits.
5. If the target is missed, publish the actual figure and open issues for the largest remaining causes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, verification only
- [x] 4. HTML mocks match the design (UI) — N/A, verification only
- [x] 5. Design system updated (UI) — N/A, verification only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [293](293-retry-failed-attempts.md), [294](294-usage-limits-and-failover.md), [296](296-detect-stalled-agents.md), [297](297-resume-interrupted-attempts.md), [298](298-resume-failed-run.md), [299](299-step-failure-policy.md), [300](300-bounded-auto-review.md), [301](301-integrate-accepted-changes.md), [302](302-drain-before-upgrade.md), [303](303-keep-computer-awake.md), [304](304-run-notifications.md), [305](305-run-budgets.md), [306](306-constant-cost-heartbeats.md).

What the code does today, read at `484e950` (0.1.215):

- Keep the simulated run in `npm run test:full`, outside the pre-push budget.
- A simulation cannot prove real agents produce good work. That is why the real run is also required.

## Result

Criteria 1, 2, 3 and 5 are done. **Criterion 4, the real 24-hour run, is open**, so this issue stays open. It needs the Mac, a second computer, agents that are signed in and a trusted repository.

- The owner was needed 1 time instead of 7 for the same 102 pieces of work: **7 times fewer. The target of 10 was missed.** [How it was measured](../detailed-designs/workflows/run-workflow/README.md#does-it-hold-for-a-night).
- The only cause that is left in the simulation is an expired sign-in: [317](317-warn-before-sign-in-expires.md).
- Five faults that it found are fixed.
- The simulated run adds about 7 minutes to `npm run test:full`.

For the real run: start a long workflow with **Merge into the target branch** and all automatic releases on, leave it for 24 hours, then record here the run's link, its score from the run's page, what you had to do, and the commits on the branch.

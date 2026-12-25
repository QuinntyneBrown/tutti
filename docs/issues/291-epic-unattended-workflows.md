# 291 — Epic: Run long workflows unattended

**Status:** Open · **Type:** Epic · **Journey:** J24 · **Effort:** 38.5 days

## Goal

Start a long workflow, leave, and come back to finished work. Get at least 10x more jobs done for each time the owner has to step in.

## How 10x is measured

Jobs completed per owner intervention, on the same fault script, before slice 293 and after the last slice. [292](292-unattended-run-score.md) defines the count and records the baseline. [307](307-unattended-soak-test.md) reports the result.

**Measured:** 7 times fewer interventions, not 10: 1 instead of 7 for the same work and faults, in a simulation ([how](../detailed-designs/workflows/run-workflow/README.md#does-it-hold-for-a-night)). A real 24-hour run is still to be done.

## What stops long runs today

Found by reading the code and past run records at `484e950` (0.1.215). No workflow was run for this investigation. The Parallel Epics planner was run against this folder.

| Cause | Today | Slice |
| --- | --- | --- |
| An agent attempt fails | The job ends and its dependents are cancelled. `maxAttempts` covers only restarts and expired leases | [293](293-retry-failed-attempts.md) |
| An agent reaches its usage limit | Not recognised. Queued jobs keep failing | [294](294-usage-limits-and-failover.md) |
| An agent hangs | Heartbeats continue and the timeout is off by default | [295](295-structured-agent-events.md), [296](296-detect-stalled-agents.md) |
| The node restarts mid-job | A fresh clone and a new conversation | [297](297-resume-interrupted-attempts.md) |
| A run has failed | It cannot be resumed. A retried job is not part of the run | [298](298-resume-failed-run.md) |
| One minor step fails | Its whole branch is cancelled | [299](299-step-failure-policy.md) |
| Work is rejected three times, or is ready for final verification | Waits for a click | [300](300-bounded-auto-review.md) |
| Changes are accepted | A person integrates them | [301](301-integrate-accepted-changes.md) |
| Tutti is updated | Running agents are stopped after about 30 s | [302](302-drain-before-upgrade.md) |
| The computer sleeps | Nothing prevents it | [303](303-keep-computer-awake.md) |
| Something needs the owner | Only drawn pauses send email | [304](304-run-notifications.md) |
| An epic in this repository is run with Parallel Epics | The planner stops at older issues it cannot read, even when they are completed or not selected | [308](308-plan-this-repository.md) |

## Slices, in suggested order

### Stop losing runs

- [x] [292 — Measure how long workflows run without the owner](292-unattended-run-score.md) — 2 days
- [x] [293 — Retry failed agent attempts automatically](293-retry-failed-attempts.md) — 3 days
- [x] [294 — Wait out agent usage limits and switch agents](294-usage-limits-and-failover.md) — 3 days
- [x] [302 — Finish running jobs before an upgrade restarts the node](302-drain-before-upgrade.md) — 2 days
- [x] [303 — Keep the computer awake while work remains](303-keep-computer-awake.md) — 1 day
- [x] [308 — Let Parallel Epics plan the issues in this repository](308-plan-this-repository.md) — 0.5 days

### Catch hangs and keep progress

- [x] [295 — Read structured progress from each agent](295-structured-agent-events.md) — 3 days
- [x] [296 — Detect and restart stalled agents](296-detect-stalled-agents.md) — 2 days
- [x] [297 — Continue an interrupted attempt where it stopped](297-resume-interrupted-attempts.md) — 3 days
- [x] [298 — Resume a failed workflow from the step that failed](298-resume-failed-run.md) — 3 days

### Remove the waits for a person

- [x] [301 — Integrate accepted changes automatically](301-integrate-accepted-changes.md) — 3 days
- [x] [300 — Release review holds automatically within limits](300-bounded-auto-review.md) — 2 days
- [x] [299 — Choose what happens when a step fails](299-step-failure-policy.md) — 2 days
- [x] [304 — Tell the owner when a run finishes or needs help](304-run-notifications.md) — 2 days

### Bound it and prove it

- [x] [305 — Set time and usage budgets for a run](305-run-budgets.md) — 2 days
- [x] [306 — Keep heartbeats cheap on day-long jobs](306-constant-cost-heartbeats.md) — 2 days
- [ ] [307 — Prove a 24-hour unattended run](307-unattended-soak-test.md) — 3 days

### Found on the way

- [ ] [317 — Warn before an agent's sign-in expires](317-warn-before-sign-in-expires.md) — 1 day

## Done when

All slices are complete, [J24](../journeys.md) is updated and [307](307-unattended-soak-test.md) records the measured improvement.

## Notes

The owner asked for a thorough investigation and follow-up issues to improve unattended long workflows, with a 10x improvement.

Start with 292 for the baseline, then 293. Today any single failed attempt can end a branch, and most other slices build on that fix. 302 and 303 are small, independent and useful straight away.

Automatic retries and releases can hide bad work or use more than expected. Reviews keep their authority in 300, skipped steps stay visible in 299 and 305 caps the total.

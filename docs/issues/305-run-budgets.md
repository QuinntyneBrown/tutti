# 305 — Set time and usage budgets for a run

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

The owner can leave a run going overnight knowing the most it can use.

## Requirements

- [L2-282](../specs/L2.md#l2-282-limits-of-a-run) — Limits of a run
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-064](../specs/L2.md#l2-064-job-time-limit) — Job time limit

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md)

## Acceptance criteria

1. Before starting, optionally set limits on elapsed time, agent time, total attempts and reported usage. No limit is set by default.
2. At 80%, notify once. At 100%, let running jobs finish, hold the remaining steps and ask the owner to raise the limit or stop.
3. Raising the limit continues the same run.
4. Count retries, repairs, reviews and nested workflows. Show usage as unavailable for agents that do not report it, and never count unavailable as zero.
5. The limits survive a restart and travel with templates and workflow files.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing number field, form field, button and inline message
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [295](295-structured-agent-events.md), [304](304-run-notifications.md).

What the code does today, read at `484e950` (0.1.215):

- Slices 293, 299 and 300 add automatic work, so a run needs a ceiling. Nothing records usage or caps a run today.
- Reported cost can differ from what a subscription is billed. Label it as reported by the agent.

## Result

Shipped as [L2-282](../specs/L2.md#l2-282-limits-of-a-run).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states options, options-invalid, limit-usage and limit-reached.
- Changing limits happens in place on the run's page.
- Computers with a Tutti older than this one don't know holds. Update them before you rely on limits.

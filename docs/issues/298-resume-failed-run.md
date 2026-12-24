# 298 — Resume a failed workflow from the step that failed

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

The owner fixes the cause and continues the same run. Finished steps keep their results.

## Requirements

- [L2-275](../specs/L2.md#l2-275-resume-a-failed-run) — Resume a failed run
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry
- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses
- [L2-261](../specs/L2.md#l2-261-nested-workflows) — Nested workflows

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md)
- [Retry](../detailed-designs/lifecycle/retry/README.md)

## Acceptance criteria

1. Given a failed run, when the owner chooses **Resume run**, then queue new attempts for failed steps, restore the steps cancelled because of them and keep every succeeded result.
2. The replacement job belongs to the run: statuses, dependents, artifacts, generated tasks and the workflow output rules all follow it. The earlier job stays in the history.
3. Allow an edit to the failed step’s prompt before resuming. Record the change on the run.
4. Work with generated jobs, nested workflows, pauses and loops. Repeated or concurrent requests create no duplicates.
5. Steps the owner cancelled on purpose stay cancelled unless selected.
6. Offer the same action through the owner API.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing dialog, checkbox, text area and inline message
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [293](293-retry-failed-attempts.md).

What the code does today, read at `484e950` (0.1.215):

- There is no route for this in `Api/WorkflowEndpoints.cs`. **Retry** on a job calls `JobSubmission.Submit(job.Draft, retryOf: id)`, which creates a job the run does not know about. The run stays Failed and its cancelled steps stay cancelled.
- The retried job also keeps the old deduplication key, `workflow:<old id>`, so `IsWorkflow` is false and it runs under different output rules.

## Result

Shipped as [L2-275](../specs/L2.md#l2-275-resume-a-failed-run).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states failed, resume, resume-busy and resume-error.
- **Retry** on a job's page is unchanged.

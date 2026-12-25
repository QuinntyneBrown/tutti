# 299 — Choose what happens when a step fails

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

One optional or repairable step no longer cancels the rest of a long run.

## Requirements

- [L2-276](../specs/L2.md#l2-276-what-happens-when-a-step-fails) — What happens when a step fails
- [L2-032](../specs/L2.md#l2-032-job-dependencies) — Job dependencies
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-255](../specs/L2.md#l2-255-job-follow-up) — Job follow up

## Design

- [Dependencies](../detailed-designs/pipelines/dependencies/README.md)
- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md)

## Acceptance criteria

1. Each step has a policy: **Stop this branch** (default, as today), **Continue without it**, or **Try a repair job**.
2. With Continue, dependents run after the failure and their prompt states which input is missing and why.
3. With repair, queue one job with the failure summary and the original assignment. If it succeeds, it stands in for the failed step.
4. A run that finished with skipped steps shows **Completed with gaps**, never a plain Succeeded, and lists them.
5. Existing templates and files keep today’s behaviour. The setting survives download and upload.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing select and inline message
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [298](298-resume-failed-run.md).

What the code does today, read at `484e950` (0.1.215):

- `WorkflowProgress.Advance` cancels a card as soon as any predecessor is Failed or Cancelled. [L2-255](../specs/L2.md#l2-255-job-follow-up) lets a follow-up job run on failure, but workflow cards have no equivalent.
- Never apply Continue to a review or verification step by default.

## Result

Shipped as [L2-276](../specs/L2.md#l2-276-what-happens-when-a-step-fails).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states step-policy and gaps.
- Browser tests of generated task lists and pauses had failed since 292 and 294, because their stub servers didn't know the new requests. Fixed here.

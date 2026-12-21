# 168 — Create jobs from a task list

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

Epic [164 — Workflows](164-epic-workflows.md)

## Goal

Turn a job’s structured task list into one follow-up job per task and show the relationship in the workflow.

## Requirements

- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Generator](../mocks/pages/workflows/generator.html), [Review](../mocks/pages/workflows/tasks-review.html), [Jobs](../mocks/pages/workflows/tasks-queued.html), [Invalid](../mocks/pages/workflows/tasks-invalid.html)
- [Cards](../design-system/components/card.html), [Forms](../design-system/patterns/forms.html)
- [Detailed design](../detailed-designs/workflows/generated-jobs/README.md)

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

Use the existing output file and schema checks. Bound the task count and handle invalid output and retries. Depends on [165](165-visual-workflows.md).

Generation is opt-in per job or loop. A marked card defaults to automatic queuing. The owner can select review before running or saving. Existing connections wait on the connected jobs. Generated jobs depend on their generator and cannot create more jobs themselves. A loop waits for pending decisions and unfinished children.

The review heading receives focus and clears the latest workflow confirmation so the buttons remain visible on a phone. A transient refresh failure leaves the last list in place while the browser retries. Pending reviews stay at the top of the list even after 100 newer runs. The queued view adds a visible task count and a failed list links directly to its parent.

Verified with a simulated peer, interrupted write, restarts, concurrent approvals, multilingual prompts, invalid output and an isolated production build in Chrome with a test agent. Browser checks cover both themes, keyboard input, touch at 320 px and the browser closing before automatic tasks finish. A combined check saved a loop as a template, blocked a repeat during review, ran both approved jobs, closed the tab, then stopped the loop and dismissed the next list on a phone layout. The check used a simulated Prompt API and an accelerated clock.

# 311 — Approve, send back or answer at a workflow pause

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

At a pause the owner can make the decision the next step needs, such as which photos to use or whether to publish, instead of only choosing Continue.

## Requirements

- [L2-286](../specs/L2.md#l2-286-decisions-at-a-pause) — Decisions at a pause
- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses
- [L2-281](../specs/L2.md#l2-281-emails-about-a-run) — Emails about a run
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Pause a workflow for owner action](../detailed-designs/workflows/pause-workflow/README.md#decisions)

## Acceptance criteria

1. A pause can ask for approval, for answers to named questions, or for both. A pause without either keeps working with Continue as it does today.
2. Questions support text, one choice, several choices and choosing from the files published by earlier steps, with image previews. Required answers are checked before the run continues.
3. Approve continues the run and passes the answers to dependent steps as named values. The answers are data, and never change a step's settings.
4. Decline asks for a reason. Per pause, it either stops that branch or sends the work back to a chosen earlier step with the reason, up to a set number of rounds.
5. The run records the decision, the answers and the time. Repeated or simultaneous submissions decide once.
6. Opening an email link never decides. No automatic policy, retry or resume can approve such a pause.
7. The controls work with touch and keyboard in both themes from 320 px through desktop. Answers survive a reload and a restart.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — [Business app workflows · 309](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=bxubt9FttUzqhBHyx4bvKa)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, the panels use existing components and tokens
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).

What the code does today, read at `034f8a29` (0.1.235):

- `POST /api/workflows/{id}/pauses/{cardId}/continue` takes no body, so a pause can only be continued.
- Pauses, their email and their recovery exist ([273](273-workflow-pause.md)).

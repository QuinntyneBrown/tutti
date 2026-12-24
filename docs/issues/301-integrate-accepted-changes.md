# 301 — Integrate accepted changes automatically

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Accepted work reaches the target branch as it is approved, so later issues build on it and nobody merges by hand.

## Requirements

- To be added (L2-NNN)
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-113](../specs/L2.md#l2-113-github-publication-checkpoints) — GitHub publication checkpoints
- [L2-031](../specs/L2.md#l2-031-run-in-the-users-session) — Run in the user's session

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md) — to be updated
- [Push a branch](../detailed-designs/agents/push-branch/README.md) — to be updated

## Acceptance criteria

1. Given integration is enabled and a review accepts a change, then queue an integration job that applies it to the target branch, runs the project checks and pushes only when they pass.
2. Integrate one change at a time per repository and branch, in dependency order. Reviews and implementation continue in parallel.
3. Given a conflict or failing checks, then return the change to its implementer with the evidence, on the current branch tip. Leave the target branch unchanged.
4. Dependents start from a revision that contains their accepted prerequisites.
5. Record the remote commit SHA for each accepted issue. A restart neither repeats nor loses an integration.
6. Integration is off by default and requires publication access.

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
- Depends on [293](293-retry-failed-attempts.md).

What the code does today, read at `484e950` (0.1.215):

- Today the origin passes earlier changes as prompt text, capped at 10,000 characters and falling back to a summary. The guide says patches are not applied automatically, and step 8 asks the owner to integrate everything before the final check.
- [211](211-rimlight-verification.md) shows the cost. The RIMLIGHT run reached 110 of 111 accepted inputs, with changes published in batches by a separate integrator, and closed without a verified final build.

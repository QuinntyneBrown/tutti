# 279 — Save Hill Climb on My Judgment in local Tutti

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Let the owner open the Hill Climb on My Judgment template from the local Workflows page and follow the seven questions from the repository walkthrough.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Workflow templates
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Workflow parameters
- [L2-259](../specs/L2.md#l2-259-workflow-run-wizard) — Workflow run wizard
- [L2-260](../specs/L2.md#l2-260-this-computer-only) — This computer only

## Design

- [The handoff](../video/24-the-handoff/README.md) and [wizard inputs](../video/24-the-handoff/inputs.json)
- [Workflow templates](../detailed-designs/workflows/workflow-templates/README.md)
- [Workflow wizard](../detailed-designs/workflows/workflow-wizard/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Requirements — N/A, existing template behavior
- [x] 2. Journeys — N/A, existing J24 walkthrough
- [x] 3. Magic Patterns — N/A, no UI change
- [x] 4. HTML mocks — N/A, no UI change
- [x] 5. Design system — N/A, no UI change
- [x] 6. Detailed design — N/A, local template configuration
- [x] 7. Verify the saved graph and wizard through review without dispatching jobs. Run `npm test`.
- [x] 8. Record verification and push the issue to main.

## Notes

Use the repository walkthrough as the source of truth. Keep the template in the local installation. The film's private source export is absent from the checkout.

Verified the saved local template `Hill Climb on My Judgment` (`728b23cf-7f5e-4d74-9741-bfa61c92fbf3`, revision 1) on the local Tutti installation (`http://localhost:7700`, version `0.1.202`):

- **Graph and settings:** 11 jobs (`spec`, `test`, `review`) with valid DAG dependencies matching the J24 walkthrough (`Draft the decision skill` -> practice replay/score rounds v1–v3 -> `Choose the lowest-cost rule` -> `Test the winning rule` alongside independent `Test unaided judgment` -> `Compare unseen results` -> `Deliver the decision skill`), `Required agent` set to `Codex only`, and `This computer only` (`localOnly`) enabled. Practice answer keys are isolated from replay steps, holdout evidence is isolated from practice steps, and the holdout answer key appears only in job 10.
- **Wizard and parameters:** All 7 workflow parameters (`Decision`, `ErrorCosts`, `StartingPoint`, `PracticeEvidence`, `PracticeAnswers`, `HoldoutEvidence`, `HoldoutAnswers`), their order (1–7), questions, hints, tooltips (`Decision`, `ErrorCosts`), and prefilled default answers match `docs/video/24-the-handoff/inputs.json`.
- **UI walkthrough without dispatch:** Opened the template from `/workflows`, confirmed `Steps for this run (11/11)`, `Workflow parameters (7)`, `Configure wizard`, readiness check, and walked through all 7 wizard questions including tooltips and `Where it's used` excerpts through `Review answers` and `Preview prompts` (11 resolved prompts, zero unexpanded placeholders, `Start run` enabled). Dismissed with `Cancel`; verified zero `POST /api/workflows` calls and unchanged run/job counts and template revision.
- **Tests:** `npm test` passed (`371` of `1856` baseline cases: `13` tooling, `37` `Tutti.Node.Tests`, `77` `Tutti.Acceptance`, `226` Angular, `18` Playwright).

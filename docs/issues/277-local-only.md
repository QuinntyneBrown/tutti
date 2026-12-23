# 277 — Run jobs and workflows on this computer only

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 3 days

## Goal

Let the owner keep a job or an entire workflow on the computer hosting Tutti. No part of that work goes to factory peers, even when this computer is busy or reconnects.

## Requirements

- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-260](../specs/L2.md#l2-260-this-computer-only) — This computer only

## Design

- [Magic Patterns · This computer only](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=rAoaYWJeYD53e6PDkd1mEi)
- [Job and workflow states](../mocks/dialogs/local-only/default.html) and [form pattern](../design-system/patterns/forms.html#local-only)
- [Detailed design](../detailed-designs/jobs/local-only/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing with green `npm test`
- [x] 8. Requirement statuses, journeys and this issue's status updated and pushed to `main`

## Notes

J07 covers submission and ledger isolation (2 days). J24 covers propagation through workflow runs (1 day). Preserve factory submission by default. The boundary is Tutti's factory network. An agent can still use its configured services.

The design and ten mock states isolate the submission controls. The full app keeps its existing job fields, workflow canvas, schedule and wizard. The mock uses links to simulate submission and failure.

The initial acceptance tests rejected the new option and the browser could not find either switch. The final checks passed 222 targeted .NET acceptance cases, 47 browser cases, the production build and all 371 cases in `npm test`. The three-node tests use simulated transport and a fake agent. They verify normal factory delivery alongside private work, direct requests for output and artifacts, and refusal of a factory job that names a private dependency. The mock, contrast and design-system checks passed. Reviewed 128 layouts in both themes from 320 to 1280 px.

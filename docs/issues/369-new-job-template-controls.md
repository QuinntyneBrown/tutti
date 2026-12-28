# 369 — Author, run, schedule and wizard-configure templated jobs in New job

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

Inside New job, the owner can define parameters, insert `{{param}}` tokens, configure wizard questions, download `.job.json`, save/update/copy templates, and run or schedule templated jobs using the exact same parameter dialog (with Monaco/Nano editor) and wizard components as workflows.

## Requirements

- [L2-316](../specs/L2.md#l2-316-job-template-controls) — Job template controls

## Design

- [Magic Patterns · Templated jobs](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=aA7KCcCaJvM79r98GbT9Js)
- HTML mocks — [parameters](../mocks/dialogs/new-job/parameters.html), [template-edit](../mocks/dialogs/new-job/template-edit.html), [imported](../mocks/dialogs/new-job/imported.html), [parameters-run](../mocks/dialogs/new-job/parameters-run.html), [wizard](../mocks/dialogs/new-job/wizard.html)
- Detailed design — [Job templates](../detailed-designs/jobs/job-templates/README.md) & [Schedule controls](../detailed-designs/scheduling/schedule-controls/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, existing tokens and workflow components reused without token/component changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Depends on [367](367-job-templates-api.md) and [368](368-schedule-templated-jobs-api.md). Unparameterized standalone jobs keep the existing 1-click submit flow.

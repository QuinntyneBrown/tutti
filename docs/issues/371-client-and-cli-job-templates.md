# 371 — Start saved job templates from Client API, Settings and tutti CLI

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 1.5 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

Owners can grant a client token access to chosen saved job templates in Settings; authorized clients and the `tutti` CLI (`tutti job-templates`, `tutti run`) can list and start them with parameter values and optional model tier overrides, following the exact same rules as saved workflows.

## Requirements

- [L2-317](../specs/L2.md#l2-317-clients-start-saved-job-templates) — Clients start saved job templates

## Design

- [Magic Patterns · Templated jobs](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=aA7KCcCaJvM79r98GbT9Js)
- HTML mock — [Client drawer](../mocks/dialogs/client/default.html)
- Detailed design — [Job templates](../detailed-designs/jobs/job-templates/README.md) & [OpenAPI](../client-api/openapi.yaml)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, reused existing WorkflowChoice and Drawer components
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Depends on [367](367-job-templates-api.md). Updates `docs/client-api/openapi.yaml` and `ClientApiContractTests.cs`. Reuses `WorkflowChoice` in `ClientDrawer`.

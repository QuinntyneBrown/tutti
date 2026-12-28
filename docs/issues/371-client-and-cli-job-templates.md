# 371 — Start saved job templates from Client API, Settings and tutti CLI

**Status:** Open · **Type:** Slice · **Journey:** J19 · **Effort:** 1.5 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

Owners can grant a client token access to chosen saved job templates in Settings; authorized clients and the `tutti` CLI (`tutti job-templates`, `tutti run`) can list and start them with parameter values and optional model tier overrides, following the exact same rules as saved workflows.

## Requirements

- [L2-317](../specs/L2.md#l2-317-clients-start-saved-job-templates) — Clients start saved job templates

## Design

- Magic Patterns — to be confirmed
- HTML mocks — to be updated for ClientDrawer
- Detailed design — [Job templates](../detailed-designs/jobs/job-templates/README.md)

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

Depends on [367](367-job-templates-api.md). Updates `docs/client-api/openapi.yaml` and `ClientApiContractTests.cs`. Reuses `WorkflowChoice` in `ClientDrawer`.

# 357 — Override model tier when starting a workflow via Client API and tutti start

**Status:** Open · **Type:** Slice · **Journey:** J22 · **Effort:** 0.5 days

## Goal

Allow client programs calling `POST /api/client/workflows/{id}/runs` and terminal users running `tutti start --tier <tier>` to select or override the workflow's default model tier at launch time. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-285](../specs/L2.md#l2-285-clients-start-saved-workflows) — Clients start saved workflows
- [L2-084](../specs/L2.md#l2-084-client-api-reference) — Client API reference
- To be added (L2-313) — Select a model tier on a workflow and its steps

## Design

- [tutti command](../detailed-designs/cli/tutti-command/README.md)
- [Run workflow](../detailed-designs/workflows/run-workflow/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed — N/A, Client API endpoint, CLI option, and API documentation only
- [ ] 4. HTML mocks match the design — N/A, no UI changes
- [ ] 5. Design system updated — N/A, no UI changes
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [354](354-workflow-model-tier-planning.md).

### Implementation scope
- Update `ClientWorkflowEndpoints.Read` (`backend/src/Tutti.Node/Api/ClientWorkflowEndpoints.cs`):
  - Allow optional `"modelTier"` alongside `"parameters"` and `"callback"`.
  - Validate `"modelTier"` is one of `frontier`, `deep-work`, `balanced`, `fast` when non-null; return 400 validation problem naming `modelTier` otherwise.
  - Because `body.GetRawText()` is already hashed into `BodyHash`, reusing an `Idempotency-Key` with a different `modelTier` automatically returns `422 idempotency-key-reused`.
- Update `ClientStart` and `ClientRuns.Start` (`backend/src/Tutti.Node/Workflows/ClientRuns.cs`):
  - Carry optional `string? ModelTier` on `ClientStart`.
  - When `start.ModelTier` is non-null, launch `template.Definition with { ModelTier = start.ModelTier }` (so steps without an explicit card-level override use the requested tier, while per-card overrides on the template remain respected unless specified otherwise in L2-313).
- Update `StartCommand` (`backend/src/Tutti.Cli/Commands/StartCommand.cs`) and `TuttiCli.Help` (`TuttiCli.cs`):
  - Add `--tier <tier>` to `tutti start`, validate against the 4 tiers (exit code 2 on invalid value), and send `"modelTier"` in the JSON body when supplied.
- Update `docs/client-api/openapi.yaml` and `docs/client-api/README.md` for `POST /api/client/workflows/{id}/runs`.
- Add backend acceptance tests and CLI tests for valid tier override, invalid tier rejection, idempotency-key conflict on different tier, and `tutti start --tier`.

### Out of scope for this slice
- Desktop and tablet workflow UIs (see [361](361-workflow-editor-default-tier.md), [362](362-workflow-card-tier-override.md), [364](364-tablet-workflow-start-model-tier.md)).

# 356 — Pass --tier on tutti submit and document job modelTier

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 0.5 days

## Goal

Let terminal users and scripts choose a model tier with `tutti submit --tier <tier>`, and document `modelTier` on the jobs endpoints in the Client API reference and OpenAPI specification. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-079](../specs/L2.md#l2-079-tutti-submit-and-tutti-jobs) — tutti submit and tutti jobs
- [L2-084](../specs/L2.md#l2-084-client-api-reference) — Client API reference
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [tutti command](../detailed-designs/cli/tutti-command/README.md)
- [Client jobs](../detailed-designs/clients/client-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, CLI command option and API documentation only
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [351](351-job-draft-model-tier.md).

### Implementation scope
- Update `SubmitCommand` (`backend/src/Tutti.Cli/Commands/SubmitCommand.cs`):
  - Add `"--tier"` to `Options`.
  - Validate `--tier` (case-insensitive input normalized to lowercase, or strict lowercase — align with `--format` which normalizes via `ToLowerInvariant()`): accept `frontier`, `deep-work`, `balanced`, `fast`; otherwise fail with exit code 2 (`CliFailure.Usage`) listing the four valid tiers.
  - When provided, include `"modelTier": "<tier>"` in the `POST /api/jobs` JSON payload; omit when not passed.
- Update `TuttiCli.Help` (`backend/src/Tutti.Cli/TuttiCli.cs`) to document `--tier frontier|deep-work|balanced|fast` under `tutti submit`.
- Update `docs/client-api/openapi.yaml` and `docs/client-api/README.md`:
  - Add optional `modelTier` enum (`frontier`, `deep-work`, `balanced`, `fast`) to the job submission request and `JobDraft` response schemas, and show a concise example.
- Add CLI unit/acceptance tests covering all 4 tiers, invalid `--tier` exit code 2, and omitted `--tier` leaving `modelTier` out of the request body.

### Out of scope for this slice
- Starting workflows with `--tier` / Client API workflow runs (see [357](357-client-and-cli-start-workflow-tier.md)).

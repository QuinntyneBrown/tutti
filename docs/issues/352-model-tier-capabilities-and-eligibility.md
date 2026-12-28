# 352 — Advertise supported model tiers and match eligible computers

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 days

## Goal

Advertise each computer's available model tiers in its capabilities, route jobs that request a tier only to computers with a ready provider configured for that tier, and report a plain waiting message when no computer can serve the requested tier. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching
- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job
- [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in) — Usage limits and sign-in
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [Eligibility](../detailed-designs/scheduling/eligibility/README.md)
- [Node settings](../detailed-designs/scheduling/node-settings/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend capability advertisement and scheduling eligibility only
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [350](350-node-settings-model-tiers-api.md) and [351](351-job-draft-model-tier.md).

### Implementation scope
- Update `NodeCapabilities.All` (`backend/src/Tutti.Node/Settings/NodeSettings.cs`):
  - For every installed (non-suspended) agent profile on this node, inspect its effective tier mapping (`settings.Apply(profile)`).
  - Advertise `tier:<slug>` (e.g., `tier:frontier`, `tier:deep-work`, `tier:balanced`, `tier:fast`) for each tier supported by at least one installed agent.
  - Also advertise `agent:<name>:tier:<slug>` for each `(installed agent, configured tier)` pair so jobs that require BOTH a specific provider (`agent:codex`) and a tier (`frontier`) never match a computer where only another provider supports that tier.
  - Confirm all emitted capability strings match `JobDraftParser.CapabilityPattern()` (`^[a-z0-9][a-z0-9:._-]{0,63}$`).
- Update `Eligibility.Required(JobDraft)` (`backend/src/Tutti.Node/Scheduling/Eligibility.cs`):
  - When `draft.ModelTier` is set:
    - If `draft.RequiredCapabilities` names a specific `agent:<name>`, require `agent:<name>:tier:<tier>`.
    - Otherwise, require `tier:<tier>`.
  - When `draft.ModelTier` is `null`, return the exact same capabilities as before.
- Update human-readable capability labels (e.g. `JobAccess.Describe` or a small helper called by `Waiting.List` in `Eligibility.cs`) so missing `tier:frontier` renders cleanly (e.g., `"Frontier model tier"`) and missing `agent:codex:tier:frontier` renders cleanly (e.g., `"codex Frontier model tier"`) in `JobWaiting.Message`.
- Check `Waiting.Suspended` (`Eligibility.cs`) so when the only provider supporting a requested tier is temporarily suspended (`usage-limit` or `signed-out`), the job reports `agent-limit` / `agent-signed-out` rather than misleadingly claiming no computer has the tier.
- Add acceptance tests covering single-node and multi-node eligibility, `agent:<name>` + `modelTier` combinations, clearing a tier in settings removing its capability, and `GET /api/jobs/{id}` waiting messages.

### Out of scope for this slice
- Worker CLI model argument passing (see [353](353-worker-resolve-model-tier.md)).
- UI warning rendering (see [359](359-new-job-dialog-model-tier.md)).

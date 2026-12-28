# 349 — Define model tiers and built-in provider defaults

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.5 days

## Goal

Define the four canonical model tiers (**Frontier**, **Deep Work**, **Balanced**, **Fast**), wire built-in default models for Claude, Codex, and Antigravity, and allow overriding any provider's tier mapping through `Tutti:Agents:<name>:Tiers` configuration. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-311](../specs/L2.md#l2-311-model-tiers-and-provider-defaults) — Model tiers and provider defaults

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend domain model and configuration only; no UI changes
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- None (first slice of [348](348-epic-model-tiers.md)).

### Built-in tier definitions and defaults
| Order | Display label | Wire slug | `claude` | `codex` | `agy` | `copilot` & custom |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Frontier | `frontier` | Astra | Fable | Carbon | `null` (unconfigured) |
| 2 | Deep Work | `deep-work` | Opus | Sol | Neon | `null` (unconfigured) |
| 3 | Balanced | `balanced` | Sonnet | Terra | Helium | `null` (unconfigured) |
| 4 | Fast | `fast` | Haiku | Luna | Flash-Lite | `null` (unconfigured) |

### Implementation scope
- Add `ModelTier` enum/helpers (e.g., `ModelTiers` in `backend/src/Tutti.Node/Agents/AgentProfiles.cs` or a dedicated `ModelTier.cs` beside it):
  - Canonical ordered list of the 4 tiers with wire slug parsing (`TryParse` accepting exact lowercase `frontier`, `deep-work`, `balanced`, `fast`) and display name formatting (`Frontier`, `Deep Work`, `Balanced`, `Fast`).
- Extend `AgentProfileOptions` (`Tutti:Agents:<name>`) with `Dictionary<string, string?>? Tiers`.
- Extend `AgentProfile` with `IReadOnlyDictionary<ModelTier, string> ModelTiers` (or equivalent immutable map):
  - Populate built-in defaults on `AgentProfile.Claude`, `AgentProfile.Codex`, and `AgentProfile.Antigravity`; leave `AgentProfile.Copilot` and custom profiles empty by default.
  - In `AgentProfile.FromConfiguration(IConfiguration)`, merge `Tutti:Agents:<name>:Tiers:<slug>` onto the baseline: a non-blank string sets/replaces that tier; an empty/whitespace string removes that tier from the provider; unknown tier keys are ignored or rejected cleanly per L2-311.
  - Add `ResolveModel(ModelTier? tier)` on `AgentProfile`: when `tier` is `null`, return `DefaultModel` (preserving existing behaviour); when `tier` is set, return the mapped model or `null` if unconfigured.
- Confirm exact CLI model string casing/values needed by `claude`, `codex`, and `agy` during step 1/6 while preserving the canonical default names above.
- Keep `AgentProfile.ArgumentTemplate` and unrestricted launch flags (`--dangerously-skip-permissions`, `--yolo`) completely untouched (`AGENTS.md`).

### Out of scope for this slice
- Database persistence or `/api/node/settings` changes (see [350](350-node-settings-model-tiers-api.md)).
- Job drafts, worker execution, or UI changes (see [351](351-job-draft-model-tier.md)–[364](364-tablet-workflow-start-model-tier.md)).

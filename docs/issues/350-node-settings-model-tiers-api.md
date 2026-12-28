# 350 — Persist per-provider model tiers in Node Settings API

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.5 days

## Goal

Let the owner read, override, clear, and persist each AI provider's four model tiers through `GET /api/node/settings` and `PUT /api/node/settings`, stored durably in the node database. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-024](../specs/L2.md#l2-024-node-accepting-controls) — Node accepting controls
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer
- [L2-311](../specs/L2.md#l2-311-model-tiers-and-provider-defaults) — Model tiers and provider defaults

## Design

- [Node settings](../detailed-designs/scheduling/node-settings/README.md)
- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend settings persistence and HTTP API only; UI is in [358](358-settings-configure-provider-tiers.md)
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [349](349-model-tier-provider-defaults.md).

### Implementation scope
- Extend `AgentSettings` and `StoredAgent` in `backend/src/Tutti.Node/Settings/NodeSettings.cs`:
  - Represent per-provider tier mappings for `frontier`, `deep-work`, `balanced`, and `fast` (nullable string per tier).
  - Distinguish an owner explicitly clearing a built-in tier (stored as disabled/empty so it stays unmapped across restarts, mirroring `TimeoutOff` in `StoredAgent`) from having no override saved (inherits the profile's built-in / `appsettings.json` default).
  - Existing SQLite `node_settings` JSON rows without tier fields must deserialize cleanly and inherit built-in defaults.
- Update `NodeSettingsParser.ParseAgent` (`NodeSettings.cs`):
  - Allow `"tiers"` as a known optional property on each agent object.
  - Validate that `"tiers"` is a JSON object whose keys are exclusively valid tier slugs (`frontier`, `deep-work`, `balanced`, `fast`); reject unknown tier keys with field errors (`agents[i].tiers.<key>`).
  - Validate each value is either `null` or a string of at most `NodeSettings.MaxModel` (128) characters; trim whitespace and treat blank string / `null` consistently per L2-311.
- Update `NodeSettingsStore.Apply(AgentProfile)` so saved per-provider tier overrides (and clears) are applied onto the resolved `AgentProfile`.
- Update `NodeEndpoints.SettingsBody` (`backend/src/Tutti.Node/Api/NodeEndpoints.cs`):
  - Include each agent's effective `tiers` object (`{ "frontier": ..., "deep-work": ..., "balanced": ..., "fast": ... }`) and `defaultTiers` object (from `AgentProfile`) in `GET` and `PUT /api/node/settings` so the UI can show current values and offer a clean reset to defaults.
- Add acceptance tests covering `GET` defaults, `PUT` custom overrides for any provider (including `copilot`), clearing a built-in tier, restarting/reloading from SQLite, and 400 validation errors for unknown tier keys or over-long model names.

### Out of scope for this slice
- Settings drawer frontend UI (see [358](358-settings-configure-provider-tiers.md)).
- Capability advertisement and worker execution (see [352](352-model-tier-capabilities-and-eligibility.md) and [353](353-worker-resolve-model-tier.md)).

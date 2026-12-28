# 358 — Configure each provider's model tiers in Settings

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.5 days

## Goal

Let the owner view, customize, clear, and reset to defaults the **Frontier**, **Deep Work**, **Balanced**, and **Fast** models for each AI provider inside the Settings drawer. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer
- [L2-311](../specs/L2.md#l2-311-model-tiers-and-provider-defaults) — Model tiers and provider defaults

## Design

- [Magic Patterns · Factory, SettingsDrawer](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) (confirm per-agent Model tiers fields before coding)
- [Node settings mocks](../mocks/dialogs/node-settings/default.html)
- [Settings parts](../design-system/components/settings-parts.html)
- [Settings drawer](../detailed-designs/web-ui/settings-drawer/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed `SettingsDrawer` `tutti-form-field`, mono `tutti-text-field`, and ghost `tutti-button` primitives)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [350](350-node-settings-model-tiers-api.md).

### Implementation scope
- Add shared tier metadata (`frontend/projects/tutti/src/app/core/model-tiers.ts`, if not yet created by a sibling UI slice) defining the 4 ordered tiers:
  1. `frontier` — **Frontier**
  2. `deep-work` — **Deep Work**
  3. `balanced` — **Balanced**
  4. `fast` — **Fast**
- Extend `AgentSettings` and `settingsFieldOf` in `frontend/projects/tutti/src/app/core/node-settings.ts` to include `tiers` and `defaultTiers` (`Record<ModelTier, string | null>`) and map `agents[i].tiers.<tier>` API errors.
- Update `SettingsDrawer` (`frontend/projects/tutti/src/app/settings/settings-drawer/settings-drawer.{ts,html,scss}`):
  - Reuse existing `tutti-form-field` and `tutti-text-field` (mono) primitives inside each agent card under a compact **Model tiers** group (4 fields: `Frontier`, `Deep Work`, `Balanced`, `Fast`), showing current configured values (built-in defaults pre-filled for `claude`, `codex`, `agy`; blank for `copilot`/custom) and a **Reset to defaults** action when any tier differs from `defaultTiers`.
  - Send `tiers` per agent in `PUT /api/node/settings` on Save and render per-tier validation errors inline; preserve edits on failed save.
  - Keep BEM class names and design tokens only (no utility classes).
- Confirm layout in Magic Patterns, update `docs/mocks/dialogs/node-settings/` (`default`, `invalid`, `busy`), update `docs/design-system/components/settings-parts.html` if needed, and add Angular unit tests + Playwright test covering edit, clear, reset, and validation error states at 320 px and 1280 px in light and dark themes.

### Out of scope for this slice
- Selecting a tier in New job, Job detail, Workflows, or Tablet views (see [359](359-new-job-dialog-model-tier.md)–[364](364-tablet-workflow-start-model-tier.md)).

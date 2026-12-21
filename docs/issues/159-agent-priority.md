# 159 — Prioritize Codex and let owners reorder agents

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 2 days

## Goal

Prefer Codex for untargeted jobs. Let the owner reorder agents in Settings on each computer.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent selection
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer

## Design

- [Magic Patterns · Factory, SettingsDrawer](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK)
- [Default order](../mocks/dialogs/node-settings/default.html) and [reordered while saving](../mocks/dialogs/node-settings/busy.html)
- [Settings parts](../design-system/components/settings-parts.html)
- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Explicit agent requirements still apply. Keep unavailable profiles in the list.

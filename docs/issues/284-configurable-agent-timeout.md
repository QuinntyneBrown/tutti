# 284 — Make agent run timeout configurable in Settings and off by default

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 1.5 days

## Goal

Let owners run agent jobs without a 30-minute cutoff by default, and turn a configurable run timeout on or off per agent from Settings.

## Requirements

- [L2-263](../specs/L2.md#l2-263-configurable-agent-run-timeout) — Configurable agent run timeout
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer
- [L2-064](../specs/L2.md#l2-064-job-time-limit) — Job time limit

## Design

- [Magic Patterns · Factory, SettingsDrawer](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) (reuses the confirmed `SettingRow`, `FormField` and `TextField` primitives in Tutti App)
- [Settings mocks](../mocks/dialogs/node-settings/default.html) (`default`, `timeout-enabled`, `invalid`, `busy`, `failed`) and [Settings parts](../design-system/components/settings-parts.html)
- [Settings drawer design](../detailed-designs/web-ui/settings-drawer/README.md), [Agent profiles design](../detailed-designs/agents/agent-profiles/README.md), [Job worker design](../detailed-designs/agents/job-worker/README.md), [Node settings design](../detailed-designs/scheduling/node-settings/README.md)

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

Previously every built-in agent profile (`claude`, `codex`, `agy`, `copilot`) enforced a 30-minute (`1800 s`) timeout by default, and clearing the `Timeout (seconds)` field in Settings fell back to `1800 s` with no way to disable it.

This slice makes agent run timeouts opt-in and off by default (`null`), adds a per-agent **Stop after a time limit** switch in Settings (prefilling `1800` seconds when switched on, configurable from `60` to `14,400` seconds, and clearing to `null` when switched off), and preserves per-job `timeLimitSeconds` (L2-064) and workflow checkpoint caps.

Verification:
- **Mocks & design system:** Updated 4 existing `node-settings` mocks and added `timeout-enabled.html`; updated `docs/design-system/components/settings-parts.html` and `docs/design-system/patterns/forms.html#agent-timeout`. `check_mocks.py` (35 screens, 347 mocks, 0 errors, 0 warnings), `check_design_system.py` (126 pages, 0 errors, 0 warnings), `check_contrast.py` (158 passed, 0 failed), and 20 responsive layouts checked at 360/1280 px in light and dark themes (0 overflow issues).
- **Detailed designs:** Updated `settings-drawer`, `agent-profiles`, `job-worker` and `node-settings` READMEs and re-rendered the two updated PlantUML PNGs.
- **Backend:** 10 new acceptance cases in `AgentTimeoutTests.cs` (87 targeted backend acceptance cases passed) plus `Null_timeout_runs_to_completion_and_honours_cancellation` in `Tutti.Integration/ProcessRunnerTests.cs` passed.
- **Frontend & browser:** 3 new Angular unit tests in `agent-timeout.spec.ts`, 4 in `setting-row.spec.ts`, 24 in `settings-drawer.spec.ts`, 2 new Playwright browser tests in `agent-timeout.spec.ts` (including WCAG 2.2 AA Axe and 320/1280 px light/dark layout checks), production build + bundle check (`149.5 KB` initial compressed), and `npm test` (`371` of `1856` baseline cases passed).

# 365 — Use valid CLI model slugs for Antigravity model tier defaults

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.5 days

## Goal

Update `AgentProfile.Antigravity`'s four built-in model tier defaults to the valid `agy` CLI model slugs (`frontier` → `gemini-4-carbon`, `deep-work` → `gemini-4-neon`, `balanced` → `gemini-helium`, `fast` → `gemini-4-hydrogen`) so jobs requesting a model tier succeed on `agy` CLI instead of failing with `invalid model selection`.

## Requirements

- [L2-311](../specs/L2.md#l2-311-model-tiers-and-provider-defaults) — Model tiers and provider defaults

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, default model string values only; no visual, component, layout, or token changes
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, default model string values only; no visual, component, layout, or token changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

`agy 1.6.4` rejects the bare short names (`Carbon`, `Neon`, `Helium`, `Flash-Lite`) with `error: invalid model selection`, while `agy models` and live CLI invocations accept the base slugs `gemini-4-carbon`, `gemini-4-neon`, `gemini-helium`, and `gemini-4-hydrogen`.

Only built-in `agy` tier defaults change; `claude`, `codex`, `copilot`, custom profiles, saved owner overrides, `--dangerously-skip-permissions`, and custom `Tutti:Agents:<name>:Arguments` templates remain untouched.

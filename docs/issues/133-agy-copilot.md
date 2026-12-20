# 133 — Support Google Antigravity and GitHub Copilot CLI

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 1 day

## Goal

Run jobs with Antigravity or GitHub Copilot using the signed-in CLI on the selected computer. Keep existing provider preferences intact.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Optional profiles

## Design

- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, existing agent rows and capability field handle these profiles.
- [x] 4. HTML mocks match the design — N/A, existing agent rows and capability field handle these profiles.
- [x] 5. Design system updated — N/A, existing agent rows and capability field handle these profiles.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Build on [132](132-codex-agent.md). The VS Code Copilot launcher can be present without a working CLI.

Verified the version probes with Antigravity 1.6.1 and standalone Copilot CLI 1.0.129. An isolated Tutti node ran a Copilot job against a local model stub and returned its text. Antigravity reached the sign-in step in an isolated home. The installed user profile separately passed `agy login --status`. No live model account was used.

The first full run failed the existing Claude capability-matching case. It passed in isolation. The full rerun passed using `DOTNET_PROCESSOR_COUNT=6 npm test` with the same set of tests.

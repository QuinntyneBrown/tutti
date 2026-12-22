# 192 — Find native Codex under the Tutti service account

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

## Goal

Find a working native Codex installation even when the interactive shell resolves an npm wrapper.

## Requirements

- [L2-105](../specs/L2.md#l2-105-find-native-codex-under-the-tutti-service-account) — Find native Codex under the Tutti service account
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-031](../specs/L2.md#l2-031-run-in-the-users-session) — Run in the user's session
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)

## Acceptance criteria

1. Respect explicit overrides. Check trusted per-user native install locations and supported npm platform layouts on Windows x64 and ARM64. Never execute a batch wrapper or interpolate a prompt into a shell.
2. Show the local probe result, path source and version. Distinguish a missing binary, invalid override, account mismatch and failed probe. Never silently replace an owner override.
3. Test paths containing spaces, stale PATH, upgrades, missing binaries and multiple installations. Reprobe without a reinstall and publish changed capabilities.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 4. HTML mocks match the design (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 5. Design system updated (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [187 — Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md).

Dependencies — [188 — Explain why a computer cannot take work](188-factory-diagnostics.md).

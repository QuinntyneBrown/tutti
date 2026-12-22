# 245 — Respect Windows Git credentials for publication

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 day

## Goal

Owner-authorized publication jobs use the signed-in Windows user's normal Git Credential Manager settings, including access to the desktop helper when required.

## Requirements

- [L2-028 — Agent profiles](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution)
- [L2-029 — Isolated job workspace](../specs/L2.md#l2-029-isolated-job-workspace)
- [L2-030 — Run the agent](../specs/L2.md#l2-030-run-the-agent)
- [L2-031 — Run in the user's session](../specs/L2.md#l2-031-run-in-the-users-session)

## Design

- [Git publication](../detailed-designs/agents/agent-profiles/README.md#git-publication)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Update L1 and L2 for Windows Git access
- [x] 2. Update J08 at start
- [x] 3. Magic Patterns N/A because the worker uses Git's existing helper
- [x] 4. HTML mocks N/A because Tutti adds no screens
- [x] 5. Design system N/A because no components change
- [x] 6. Document publication and credential handling
- [x] 7. Observe failing acceptance tests, implement and run `npm test`
- [x] 8. Update statuses and journeys and push to `main`

## Notes

On Windows a dry run with terminal prompts disabled opened the desktop helper. Adding Tutti's forced `GCM_INTERACTIVE=never` failed immediately under the same account. A successful public fetch does not establish write access.

Three acceptance cases failed before implementation. Fake Git simulates a public fetch and a dry run requiring desktop interaction. Tests cover inherited helper settings, an explicit opt-out, checkout error sanitization and an ordinary job on the same worker.

Four additional cases reproduced missing sign-in guidance for checkout, fetch, push dry run and branch push (L2-029 AC5, L2-030 AC8 and L2-031 AC7). The worker recognizes the English diagnostics from Git and Git Credential Manager. It reports the operation without copying helper output. A permission denial alone keeps its access error.

After sign-in, the worker's Git check fetched from GitHub and completed a push dry run in a fresh checkout on Windows with both prompts disabled. The broader suites ran separately on Windows and Linux, with the rotation tests passing on retry. After integrating the desktop helper policy, `npm test -- .net` passed all 43 affected acceptance cases and five real Git integration tests.

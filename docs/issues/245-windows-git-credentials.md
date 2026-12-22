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

Three acceptance cases failed before implementation. Fake Git simulates a public fetch and a dry run requiring desktop interaction. Tests cover inherited helper settings, an explicit opt-out, checkout error sanitization and an ordinary job on the same worker. No live Windows authentication was attempted.

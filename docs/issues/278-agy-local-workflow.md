# 278 — Prioritize agy and verify a local Desktop workflow

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.5 days

## Goal

Use agy first on this computer and keep Codex available as a fallback. Verify that a workflow runs here and writes two text files to the local Desktop outside OneDrive.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent selection
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Agent priority
- [L2-260](../specs/L2.md#l2-260-this-computer-only) — This computer only

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)
- [Local jobs and workflows](../detailed-designs/jobs/local-only/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Requirements — N/A, existing settings and routing
- [x] 2. Journeys — N/A, no change to J05
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no UI changes
- [x] 6. Detailed design — N/A, local configuration and verification only
- [x] 7. Verify agent selection, local execution and file contents. `npm test` passed.
- [x] 8. Record results and push to main

## Notes

Upgraded the Windows installation to 0.1.202 for local-only routing. Added agy to the profile's allowed agents and saved agy first, followed by Codex. Both were detected after restart.

Ran a two-step workflow with This computer only enabled and the mesh disconnected. Neither job specified an agent. The worker log confirmed agy ran both steps on this node. The second step copied a word chosen by the first from its result summary. All job events used private sequence numbers.

Saved the two artifacts through the local API to new files on the unsynced Desktop. Both checksums matched after restart. Restored the original network configuration, job kinds and paused worker setting. Windows folder redirection was unchanged.

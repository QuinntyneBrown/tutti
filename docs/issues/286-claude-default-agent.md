# 286 — Make Claude the default agent on this computer

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.25 days

## Goal

Run jobs that name no agent with Claude instead of agy, through configuration only. Redeploy the local node and confirm that it takes and completes jobs with Claude.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent selection
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Agent priority

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Requirements — N/A, existing settings and routing
- [x] 2. Journeys — N/A, no change to J05
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no UI changes
- [x] 6. Detailed design — N/A, local configuration and verification only
- [x] 7. Verify agent selection and job completion. `npm test` passed.
- [x] 8. Record results and push to main

## Notes

Supersedes the agent order from [278](278-agy-local-workflow.md) on LAPTOP-C0RT0N4M. No code changed.

Two settings kept Claude from being offered at all: `allowed-agents.txt` listed only agy and codex, and `TUTTI_AGENT_CLAUDE_BIN` pointed at a folder instead of an executable. Added claude to the file, pointed the variable at the native `claude.exe` from the npm package, and saved the priority as claude, codex, agy. agy stays available to jobs that require `agent:agy`.

Upgraded the installation from 0.1.207 to 0.1.210. Two jobs limited to this computer, with no required agent, ran with Claude and succeeded. One answered a prompt and the other published a file artifact. The worker log names claude for both.

Agent priority is saved per computer. Other computers in the factory keep their own order.

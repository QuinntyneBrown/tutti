# 205 — Deliver large Codex prompts across a mixed-version factory

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 1 day

## Goal

Keep large submissions reviewable on long runs. A Windows peer failed to start both review attempts for a 22,137-character draft after Tutti appended the schema and prior job summaries. Preserve all evidence and reserve oversized reviews for compatible workers.

## Requirements

- [L2-028 — Agent profiles](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution)
- [L2-093 — Workflow tasks](../specs/L2.md#l2-093-jobs-from-workflow-tasks)

## Design

- [Agent execution](../detailed-designs/agents/agent-profiles/README.md)
- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A — only worker input transport and capability matching change.
- [x] 4. HTML mocks match the design (UI) — N/A — only worker input transport and capability matching change.
- [x] 5. Design system updated (UI) — N/A — only worker input transport and capability matching change.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Preserve the built-in sandbox, timeout, workspace and model. Keep custom argument templates unchanged. Cover quoted, multi-line and non-ASCII input, a blocked pipe, malformed or failed probes and mixed worker versions. Do not log input or persist another copy in a temporary prompt file.

## Verification

The two initial acceptance tests reproduced the literal argument and unrestricted assignment. The updated tests account for prior summaries, retain the complete change and exclude an older worker only for a large job. The process integration suite exercised full output pipes, an unread input pipe, early closure and exact UTF-8 delivery on macOS. Windows capability selection was simulated.

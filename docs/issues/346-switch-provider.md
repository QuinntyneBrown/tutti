# 346 — Switch and advertise the default provider

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 0.5 days

## Goal

Let an owner switch this node to Codex and advertise its preference with one repeatable command.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent priority and availability

## Design

- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, CLI only
- [x] 4. HTML mocks match the design — N/A, CLI only
- [x] 5. Design system updated — N/A, CLI only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Supersedes the local preference from [286](286-claude-default-agent.md). Other configured providers remain available for targeted jobs when usable.

Ran `node scripts/switch-provider.mjs` on M5. The saved order changed from Claude first to Codex first. The local node reported `agent:codex` and `label:default-provider-codex`. The command test failed before implementation and passed afterward. All 371 pre-push cases passed.

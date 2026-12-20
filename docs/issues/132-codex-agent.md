# 132 — Support Codex CLI alongside Claude Code

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 1 day

## Goal

Run jobs with a locally installed Codex CLI, alone or alongside Claude Code. Allow jobs to request Codex through the existing capability field.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health with optional built-in agents

## Design

- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)
- [Health and metrics](../detailed-designs/observability/health-and-metrics/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend profile data uses the existing agent rows and capability input.
- [x] 4. HTML mocks match the design — N/A, backend profile data uses the existing agent rows and capability input.
- [x] 5. Design system updated — N/A, backend profile data uses the existing agent rows and capability input.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Extend [014](014-agent-profiles-and-probe.md). Keep custom argument templates and existing Claude jobs working.

The installed Codex CLI (0.179.0) completed a job submitted to an isolated node with a local test server providing the model response. The test used a scratch workspace outside Git. The node reports both profiles even when only one CLI is available.

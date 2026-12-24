# 295 — Read structured progress from each agent

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

## Goal

Tutti knows what an agent is doing, which session it is in and how much it has used while the job runs.

## Requirements

- [L2-272](../specs/L2.md#l2-272-what-the-agent-reports-while-it-works) — What the agent reports while it works
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)
- [Local output](../detailed-designs/output/local-output/README.md)

## Acceptance criteria

1. Given built-in Claude, when a job runs, then use its streaming JSON output and record session ID, last activity, turns and reported usage.
2. Given built-in Codex, then do the same from its JSON Lines output.
3. Given Antigravity, Copilot or a custom argument template, then keep plain text and mark the missing fields unavailable. Never rewrite a custom template.
4. The job page keeps showing readable text, not raw JSON. Redaction runs before anything is stored or streamed.
5. The final summary, output file, schema checks and exit rules behave as before.
6. Given an unknown or malformed event, then keep the line as text and continue.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing facts list
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- Claude runs with `--output-format text` (`Agents/AgentProfiles.cs`), so the worker gets the answer but no session ID or usage. `JobWorker.Activity` counts lines and bytes only.
- Vendor references, checked 24 December 2026: [Claude Code headless mode](https://code.claude.com/docs/en/headless.md) documents `stream-json` and resuming by session ID. [Codex non-interactive mode](https://developers.openai.com/codex/noninteractive) documents `--json` and `codex exec resume`. Confirm the flags against the installed versions before coding.
- Slices 296, 297 and 304 depend on this.

## Result

Shipped as [L2-272](../specs/L2.md#l2-272-what-the-agent-reports-while-it-works).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), state job-activity.
- Flags and event fields were checked against the published SDK types: `@anthropic-ai/claude-agent-sdk` 0.3.358 and `@openai/codex-sdk` 0.180.0. No signed-in CLI was available, so the fixtures follow those types and aren't recordings.
- The local output design needed no change: lines are already readable when they reach `OutputLog`.

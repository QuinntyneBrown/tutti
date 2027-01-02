# 550 — Start every agent with long instructions

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

A job with a long prompt or a large result runs and is evaluated with any agent on any computer, instead of being retried for ever.

## Requirements

- [L2-357](../specs/L2.md#l2-357-start-an-agent-with-long-instructions) — Start an agent with long instructions

## Design

- [Long instructions for other agents](../detailed-designs/agents/agent-profiles/README.md#long-instructions-for-other-agents)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-008 already covers it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (worker only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (worker only) — HTML mocks match the design (UI)
- [x] 5. N/A (worker only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Windows refused to start the installed Claude Code with an argument of 40,000 characters. Tutti accepts prompts of up to 65,536 characters, and the evaluator's instructions hold the job's result. Eight results in this computer's ledger are between 27,000 and 227,000 characters long. Since a start error is tried again without an end, such a job would never have finished.

No job in the local logs had failed this way yet. Until now, only Codex had a way around the limit.

The tests use scripted agents. They check that the command fits Windows' limit and that the file holds the whole text. No real model was asked to follow such a file. Claude Code may also read a prompt from standard input, but a trial of that timed out, so it isn't used.

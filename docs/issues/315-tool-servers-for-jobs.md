# 315 — Connect tool servers to chosen jobs

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

A step can use a business app through its own tools, over the Model Context Protocol (MCP), instead of guessing at its screens.

## Requirements

- [L2-290](../specs/L2.md#l2-290-tool-servers-for-jobs) — Tool servers for jobs
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Job access](../detailed-designs/agents/job-access/README.md)

## Acceptance criteria

1. In Settings, the owner adds a tool server by name, as a local command or an `https` address, with an optional sign-in from 314, and tests the connection.
2. A step asks for tool servers by name. Only computers that offer them, with an agent that supports them, can take the job.
3. The agent gets only the servers its step asked for from Tutti, for that attempt. The owner's own agent configuration files are not changed.
4. If a requested server cannot start or sign in, the job fails before the agent does any work, with a reason that names the server.
5. The job's page shows which tools were called, with values redacted.
6. Claude Code, Codex, Antigravity and GitHub Copilot are each checked. An agent that cannot be given servers per run is reported as unsupported.
7. Server processes stop with the attempt, also after a timeout, a cancel or a crash.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — [Business app workflows · 309](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=bxubt9FttUzqhBHyx4bvKa)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — no new component; the dialog and panels use existing ones
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).
- Depends on [314](314-named-sign-ins-for-jobs.md).

What the code does today, read at `034f8a29` (0.1.235):

- `AgentEvents.cs` recognises MCP calls in agent output. Nothing in Tutti configures, checks or matches tool servers.
- Built-in Codex jobs on Windows are told not to launch Chromium directly (L2-030 AC6), so a browser is not a dependable way to operate an app there.
- The studio's own tool server is work for the studio's repository.

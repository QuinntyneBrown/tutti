# 297 — Continue an interrupted attempt where it stopped

**Status:** Open · **Type:** Slice · **Journey:** J14 · **Effort:** 3 days

## Goal

A restart three hours into a job costs minutes, because the next attempt keeps the checkout and the agent conversation.

## Requirements

- To be added (L2-NNN)
- [L2-026](../specs/L2.md#l2-026-recover-interrupted-jobs-at-start-up) — Recover interrupted jobs at start-up
- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace

## Design

- [Start-up recovery](../detailed-designs/lifecycle/startup-recovery/README.md) — to be updated
- [Job workspace](../detailed-designs/agents/job-workspace/README.md) — to be updated

## Acceptance criteria

1. Given a job was interrupted on this computer and its checkout is intact, when it runs again here, then reuse the checkout and resume the recorded agent session.
2. Given the session cannot be resumed, then start a new session in the kept checkout and tell the agent which attempt this is, why the last one ended, and the commits and uncommitted files already there.
3. Given another computer takes the job, then start from the last pushed checkpoint, or a clean checkout, with the same attempt notes.
4. Given the checkout is damaged, on another revision or fails its checks, then set it aside as today and start clean.
5. After two resumed attempts fail, start the next one clean.
6. Prefer the original computer for a short, bounded time, then let any eligible computer claim the job.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [293](293-retry-failed-attempts.md), [295](295-structured-agent-events.md).

What the code does today, read at `484e950` (0.1.215):

- [246](246-protect-interrupted-work.md) keeps the old checkout, but `WorkspaceProvider.CreateAsync` renames it to `.attempt-*` and the retry starts from a new shallow clone.
- `JobWorker.Preamble` says nothing about earlier attempts, so the agent cannot look for that work.

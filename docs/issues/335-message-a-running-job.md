# 335 — Send a message to a running job

**Status:** Open · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

## Goal

When an agent goes the wrong way, the owner tells it so from the job's page. It goes on with its work so far, instead of being cancelled and started again.

## Requirements

- To be added (L2-NNN)
- [L2-272](../specs/L2.md#l2-272-what-the-agent-reports-while-it-works) — What the agent reports while it works
- [L2-274](../specs/L2.md#l2-274-go-on-from-the-last-attempt) — Go on from the last attempt
- [L2-255](../specs/L2.md#l2-255-job-follow-up) — Job follow up

## Design

- [Job detail](../detailed-designs/web-ui/job-detail/README.md) and [Agent profiles](../detailed-designs/agents/agent-profiles/README.md) — to be updated

## Today

The owner can watch a job's output, cancel it, or create a follow-up that starts when it ends. Nothing reaches an agent that is running.

## Acceptance criteria

1. The page of a running job has **Send message**, with text of up to 4,000 characters. It also works for a job on another computer in the factory.
2. For Claude Code and Codex, the worker stops the agent and resumes its session in the same checkout, with the message. This uses no attempt. The page says beforehand that the command that runs now is stopped.
3. For an agent without sessions, a new session starts in the same checkout with the message and the notes of L2-274. The page says so beforehand.
4. The job's page lists each message with its time and whether it is waiting, delivered or came too late. A message for a job that ended meanwhile starts nothing.
5. The same message sent twice by a retried request is delivered once. A message that waits is still delivered after a restart.
6. Only the owner can send one. Messages are redacted like prompts, and count as interventions in the run's score (L2-269).
7. A message doesn't change the job's repository, branch, access or checks.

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

- Parent epic [332 — Keep code lean with cleanup runs](332-epic-code-cleanup.md).
- From the video at [5:51](https://www.youtube.com/watch?v=EFejzwBLAVo&t=351s): the presenter messages a subagent directly to steer or stop it.
- Stopping and resuming uses what L2-274 already has. Check first whether an agent's own command can take a message without a stop. If so, prefer that.
- A stop during a push needs care: see how [297](297-resume-interrupted-attempts.md) treats publications.

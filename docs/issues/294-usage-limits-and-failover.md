# 294 — Wait out agent usage limits and switch agents

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 3 days

## Goal

When an agent reaches its usage limit overnight, work moves to another agent or waits for the reset. It does not burn through the queue.

## Requirements

- [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in) — Usage limits and sign-in
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)
- [Eligibility](../detailed-designs/scheduling/eligibility/README.md)

## Acceptance criteria

1. Given an agent reports a usage or rate limit, then suspend that profile on that computer until the reported reset time, or with growing waits when no time is given. The job returns to the queue without using an attempt.
2. Given a job with no required agent, when its profile is suspended, then the next ready profile in Agent priority may take it, on this computer or a peer.
3. Given an explicit `agent:<name>` or a workflow required agent, then wait. Never substitute.
4. Given a sign-in failure, then the job returns to the queue without using an attempt and the profile stays suspended until its check passes.
5. Show the suspended profile, the reason and the expected resume time in Settings and on waiting jobs. Peers see the change in capabilities.
6. Test ten queued jobs hitting a limit: none ends Failed, and all finish after the simulated reset.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing inline message and agent check
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [293](293-retry-failed-attempts.md).

What the code does today, read at `484e950` (0.1.215):

- A search of the backend finds no handling of usage or rate limits. A limited CLI stays `Installed`, so the worker keeps claiming jobs and failing them, which cancels their dependents.
- [193](193-agent-readiness.md) already suspends a profile after a sign-in failure, but the job that found the problem still ends Failed.
- Collect real limit messages from each CLI as fixtures. Treat an unrecognised message as an ordinary failure.

## Result

Shipped as [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states agent-waiting and settings-agents.
- The fixtures come from public reports of each CLI's wording, not from a limit met on a real account. A wording that isn't known yet still fails as before, with its retries (L2-270).

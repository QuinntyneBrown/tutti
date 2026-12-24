# 296 — Detect and restart stalled agents

**Status:** Open · **Type:** Slice · **Journey:** J14 · **Effort:** 2 days

## Goal

A hung agent is stopped and retried within minutes instead of holding a slot until morning.

## Requirements

- To be added (L2-NNN)
- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — Lease and job heartbeat
- [L2-263](../specs/L2.md#l2-263-configurable-agent-run-timeout) — Configurable agent run timeout

## Design

- [Lease and heartbeat](../detailed-designs/lifecycle/lease/README.md) — to be updated
- [Job worker](../detailed-designs/agents/job-worker/README.md) — to be updated

## Acceptance criteria

1. Given an agent with structured events, when it shows no activity for the configured interval, then stop its process tree and requeue the job with cause `stalled`, using an attempt.
2. Given a long tool call such as a build or test run is in progress, then use a separate, longer limit.
3. Given an agent without structured events, then only warn on the job. Do not stop it on silence alone.
4. The interval is configurable per agent and can be turned off. The job page shows the time since last activity.
5. Given a quiet but healthy fixture inside its limit, then it is never stopped.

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

- The heartbeat proves only that the node is alive. `HeartbeatAsync` writes every 5 s whatever the agent is doing.
- [284](284-configurable-agent-timeout.md) turned the run timeout off by default, so nothing ends a hung run today. A fixed timeout would also kill healthy long jobs, which is why this watches activity.
- `LastOutputMs` already exists for telemetry but nothing acts on it.

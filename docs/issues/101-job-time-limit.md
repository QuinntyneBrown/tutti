# 101 — Give a job a time limit

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 1.5 days

Epic: [100 — Client jobs API](100-epic-client-jobs-api.md)

## Goal

A job can carry a time limit. The computer that runs it stops the agent when the limit is reached, and the job fails with "Timed out after N s".

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-064](../specs/L2.md#l2-064-job-time-limit) — Job time limit (AC1-AC4)
- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job: the draft gains `timeLimitSeconds`
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent: the run's timeout is the shorter of the job's limit and the profile's timeout

## Design

- Detailed design, written at step 6: updates to `docs/detailed-designs/agents/job-worker/README.md` and `docs/detailed-designs/jobs/submit-job/README.md`

## Depends on

- [011 — Submit a job through the API](011-submit-a-job.md)
- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)

## Scope

- `timeLimitSeconds` in the draft parser (an integer from 60 to 14,400), in `JobCreated` and in the job read model.
- The worker's timeout: the shorter of the job's limit and the profile's timeout, counted from the agent's start.

## Out of scope

- Showing the time limit on the job's page: the Job Detail design has no such fact.
- A time limit field in the New job dialog.
- A deadline that also counts the time in the queue.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-064 AC1**: Given `timeLimitSeconds: 60` and an agent that runs for 2 minutes, when the job runs, then after 60 s (±2 s) the agent's process tree is stopped, and the job is `Failed` with the summary "Timed out after 60 s".
- **L2-064 AC2**: Given `timeLimitSeconds: 600` on a computer whose agent timeout is 300 s, when the agent runs longer, then it is stopped after 300 s with the summary "Timed out after 300 s".
- **L2-064 AC3**: Given `timeLimitSeconds` of 59, of 14,401 or of `"10m"`, when the draft is posted, then the response is `400` with an error keyed `timeLimitSeconds`.
- **L2-064 AC4**: Given a job with `timeLimitSeconds: 600` that waited 10 minutes in the queue, when its agent starts, then the agent still gets the full 600 s.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-064 Implemented; L2-020 (the draft gains `timeLimitSeconds`) and L2-030 (the job's limit shortens the timeout)
- [x] 2. Journeys updated at start — J19 stays 19 days; 39% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change: the designs show no time limit; a job that runs out fails with the summary the page already shows
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change: the designs show no time limit; a job that runs out fails with the summary the page already shows
- [x] 5. Design system updated (UI) — N/A: no visible change: the designs show no time limit; a job that runs out fails with the summary the page already shows
- [x] 6. Detailed design written — [agents/job-worker](../detailed-designs/agents/job-worker/README.md) and [jobs/submit-job](../detailed-designs/jobs/submit-job/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `JobTimeLimitTests.cs` (12 tests, two nodes for a peer that runs the job): the drafts with a limit were refused as an unknown property first
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The rule applies to every job, from a client or from the UI.
- AC1's 60 s (±2 s) is the runner's: the worker hands it a 60 s timeout when the agent starts, and `ProcessRunner` stops the tree when that timer fires on its `TimeProvider` (SIGTERM, then the tree after 5 s), as for L2-030 AC3. The acceptance tests check the timeout the worker hands over and the summary, without waiting a real minute.
- A peer still on an older version refuses a draft with `timeLimitSeconds` as an unknown property (L2-046), so such a job runs only on updated computers.

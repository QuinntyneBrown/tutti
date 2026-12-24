# 293 — Retry failed agent attempts automatically

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 3 days

## Goal

A crash, a dropped connection or a failed checkout costs a few minutes instead of ending the run.

## Requirements

- [L2-270](../specs/L2.md#l2-270-automatic-retries) — Automatic retries
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent
- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry
- [L2-064](../specs/L2.md#l2-064-job-time-limit) — Job time limit

## Design

- [Retry](../detailed-designs/lifecycle/retry/README.md)
- [Job worker](../detailed-designs/agents/job-worker/README.md)

## Acceptance criteria

1. Given attempts remain, when an attempt ends in a transient failure (agent crash, network error, checkout or fetch failure, start failure), then requeue the same job ID with the attempt used. Dependents stay Blocked.
2. Wait 30 s, 2 min, then 10 min, with jitter, before the next attempt. The wait survives a restart and is visible on the job.
3. Given the output is missing, is not JSON or misses its schema, then retry once with the validation errors in the prompt.
4. Given a reported blocker (`TUTTI_FAILED` or `failure`), a cancellation, an invalid publication contract, the job’s own time limit or `maxAttempts: 1`, then fail at once as today.
5. Given a publication job that already pushed, when it is retried, then it starts from the remote tip and does not repeat the published commit.
6. Given peers on an older version, then no peer claims the job before its wait ends, or the issue records why that cannot be guaranteed.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, the existing job page shows the wait through its current attempt and reason fields
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [292](292-unattended-run-score.md).

What the code does today, read at `484e950` (0.1.215):

- **Largest gap found.** `maxAttempts` defaults to 3, but only a node restart or lease expiry uses it. In `Worker/JobWorker.cs`, a non-zero exit, a timeout, a checkout failure and a schema mismatch all call `Complete(… Failed …)`, and `JobReducer` makes that terminal.
- The failure then cancels every dependent (`DependencyOutcome.Of`, `WorkflowProgress.Advance`).
- Illustration, not a measurement: with a 2% chance of failure per step, a 50-step chain finishes 36% of the time. With three independent attempts it finishes over 99.9% of the time. Real failures are partly correlated, so expect less.
- Keep the exit classification in one place. Slices 294 and 296 add causes to it.

## Result

Shipped as [L2-270](../specs/L2.md#l2-270-automatic-retries).

- **Criterion 6:** a peer on an older version can claim the job before its wait ends. Older versions read only the event's known fields, and an event type they don't know would break their ledger. The cost is one attempt started early, never an extra attempt.
- A worker that isn't signed in to Git, has no Git identity or has a detached revision still fails the job at once, because only the owner can fix it.
- Step 5 is N/A: the job page uses the existing fact component. It gained **Next attempt** and **Last attempt**, as drawn in Magic Patterns ([Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), state job-retry) and in the [mock](../mocks/pages/unattended/job-retry.html).
- Tests that looked at a single failed attempt now ask for `maxAttempts: 1`.

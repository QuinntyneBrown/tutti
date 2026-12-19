# 016 — Run the agent with a local worker

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 4 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

A node with a free slot picks its own queued jobs, starts the agent with the standard preamble, records output and outcome, and never lets one bad job stop the worker.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent (AC1-AC4)
- [L2-010](../specs/L2.md#l2-010-network-interface-selection) — Network interface selection (AC3: isolated mode runs its own jobs)

## Design

- [Detailed design](../detailed-designs/agents/job-worker/README.md)

## Depends on

- [011 — Submit a job through the API](011-submit-a-job.md)
- [014 — Agent profiles and CLI probe](014-agent-profiles-and-probe.md)
- [015 — Isolated job workspace and repository checkout](015-isolated-job-workspace.md)

## Scope

- Worker loop with slots and highest-priority-then-oldest selection, writing `JobClaimed`, `JobStarted` and `JobCompleted` locally.
- Preamble with job ID, workspace and the closing-summary instruction.
- Exit code, last 4000 characters of output, timeout that kills the process tree.
- Output written to the job's output log (no streaming yet).

## Out of scope

- Multi-node claiming (slice 050).
- Live streaming (slices 062-063).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-030 AC1-AC4 with the fake runner.
- L2-010 AC3: with no interface, a submitted job runs locally.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Until claiming between nodes (050) the worker writes `JobClaimed` directly. Slots come from `Tutti:Worker:Slots` until node settings (047).
- `GET /api/jobs/{id}/output` returns the recorded output as text; slice 062 adds the live stream.

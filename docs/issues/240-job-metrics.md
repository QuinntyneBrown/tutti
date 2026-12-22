# 240 — Report current work, timing and results

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Operators can see what a node is doing and how long each attempt took.

## Requirements

- [L2-240 — Report current work, timing and results](../specs/L2.md#l2-240-report-current-work-timing-and-results)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md#report-current-work-timing-and-results)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI changes
- [x] 4. HTML mocks match the design (UI) — N/A, no UI changes
- [x] 5. Design system updated (UI) — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing (`TelemetryWorkTests`, telemetry/command suite and `Tutti.Node.Tests` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The concurrency follow-up covers queues larger than one page, stable attempt and artifact IDs, safe repository URLs and progress from the executing agent. The live host test checks all twenty datagrams and at least 200 fields. These remain backend-only changes.

Group queue, current job, workflow, agent, progress, timing, results and command state alongside the machine groups. Include job and attempt IDs, repository, stage, active task, queue delay, elapsed time, retries, final duration, outcome, exit code, artifact references and totals. Preserve the last result while idle. Cover hundreds of distinct fields across both slices.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)

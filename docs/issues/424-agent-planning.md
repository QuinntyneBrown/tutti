# 424 — Agent planning and recovery

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Give local owner agents a machine-readable history, forecast, diagnosis and recovery command.

## Requirements

- [L2-333](../specs/L2.md#l2-333-agent-planning-and-recovery) — Agent planning and recovery

## Design

[Detailed design](../detailed-designs/observability/factory-recovery/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A (no graphical interface change)
- [x] 4. HTML mocks match the design (UI) — N/A (no graphical interface change)
- [x] 5. Design system updated (UI) — N/A (no graphical interface change)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [422](422-agent-operations.md). Report gaps, job outcomes, worker readiness and blockers. Size batches of approved work, use bounded diagnostics repair on request, then recheck. Never retry jobs or submit unapproved work. Compare throughput on comparable windows and report insufficient evidence for an unmeasured gain.

## Operator guide

Run `scripts/tutti-plan --hours 168` from the checkout on the owner computer. It reads the local Gantt API, capability and path evidence, peer receipt positions and sync state. Output is JSON, one report per cycle. Keep reports private. They include computer names, job titles and factory IDs.

- `--history-hours 24` compares two adjacent 24-hour windows by successful completions per hour. A missing baseline or compacted history cannot establish a gain. Repeat with the same workload, machines, validation and sign-in state before attributing an improvement.
- `--check` asks known peers to confirm a fresh direct round trip. A positive result checks transport. Check worker readiness and ledger progress separately.
- `--repair` includes the path check and requests the existing diagnostics refresh for an offline, suspect, unreachable or agentless worker. Read the post-check worker reasons and remaining blockers. The command cannot restart an unreachable peer, change credentials or bypass pauses.
- `--cycles 60 --interval 60` samples for about an hour. The loop stops after the requested count. A failed sample emits an error and the next cycle reconnects.
- `--minutes-per-job 30` converts the unfilled slot-hours into a rough count of independent jobs. For actual planning, pass `--backlog tasks.json` containing up to 10,000 approved tasks. The example below needs one hour on an eligible computer and then half an hour for review.

```json
[
  {"id":"build","minutes":60,"requires":["agent:codex","tool:git"]},
  {"id":"review","minutes":30,"after":["build"],"localOnly":true}
]
```

Optional `nodes` restricts a task to a list of worker IDs. The command places each task in the earliest continuous compatible gap after its prerequisites. It reports unplaced tasks and remaining capacity. Unconfirmed paths need review before relying on their placements. Recompute after submitting approved work through the normal workflow runner. This command never enqueues, cancels or retries a job.

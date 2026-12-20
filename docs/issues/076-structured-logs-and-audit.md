# 076 — Structured logs and job audit

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2.5 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

The node writes rolling JSON logs with node, job and peer IDs, so one job's whole story can be found by its ID.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-053](../specs/L2.md#l2-053-structured-logs-and-job-audit) — Structured logs and job audit (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/observability/logging/README.md`

## Depends on

- [050 — Claim protocol](050-claim-protocol.md)

## Scope

- JSON console and file sinks, daily roll, 14-day retention, redaction enricher from slice 017.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-053 AC1.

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

- Taken by stream A, which had finished its own slices; it was unclaimed and ready.
- No logging library was added. `JsonLogProvider` (`backend/src/Tutti.Node/Observability`) writes the JSON itself, behind the `RedactingLoggerFactory` from 017.
- `StructuredLogTests` (3) failed first because no `logs` folder was written. They cover:
  - following one job by its ID: claim, start, exit code 3, failure
  - the `peerId` field, and redaction
  - the daily roll and the 14-day retention, on a fake clock
- Not tested: the heartbeat-failure line. No test can make recording a heartbeat fail. The line is written inside the run's job scope and names `{JobId}`, so filtering by job ID finds it.
- Real host: the node, run with redirected output, wrote JSON lines to stdout and to `logs/tutti-<date>.jsonl`. The lines before storage loads the identity have no `nodeId`.

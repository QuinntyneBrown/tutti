# 261 — Preserve successful completion across delayed heartbeats

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

A peer can receive success before a missing heartbeat. Keep the result intact when replication fills the gap or delivers a newer heartbeat.

## Requirements

- [L2-025 AC11](../specs/L2.md) — Delayed heartbeat delivery after success

## Design

- [Detailed design](../detailed-designs/lifecycle/lease/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend regression test only, no UI changes.
- [x] 4. N/A — backend regression test only, no UI changes.
- [x] 5. N/A — backend regression test only, no UI changes.
- [x] 6. Detailed design written
- [x] 7. Regression fails with a simulated defect and passes with the original reducer. `npm test` passes.
- [x] 8. Requirement statuses, journeys and this issue's status updated, pushed to `main`

## Notes

The receiver decodes ledger batches and admits them through the normal peer event gate. Delivering success ahead of the missing heartbeat exercises out-of-order replay. The test checks the entire stored job after gap repair and again after a later heartbeat arrives alongside a duplicate. Both unique heartbeats remain in history.

A temporary reducer change that reopened successful jobs on heartbeat made the assertion fail with Running instead of Succeeded. Restoring the existing terminal guard passed the regression. Production code and timeouts are unchanged.

Validate with `dotnet test backend/tests/Tutti.Acceptance --filter FullyQualifiedName~Delayed_heartbeats_preserve` and `npm test`.

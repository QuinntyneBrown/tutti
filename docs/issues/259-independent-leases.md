# 259 — Keep leases independent for two jobs on the same worker

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

When ledger traffic stalls, an announcement for one job could mask a lost sibling on the same worker. Recover only the silent job.

## Requirements

- [L2-025 AC10](../specs/L2.md) — Independent job leases

## Design

- [Detailed design](../detailed-designs/lifecycle/lease/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend regression coverage only, no visible changes.
- [x] 4. N/A — backend regression coverage only, no visible changes.
- [x] 5. N/A — backend regression coverage only, no visible changes.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The monitor already checks the exact job ID. The new acceptance test partitions a two-slot worker after both observers receive heartbeats for both jobs. For 32 simulated seconds the observers hear announcements listing just one job. Both must retain its owner and attempt count and record exactly one lease-expired requeue for the other job.

Temporarily matching any running job instead of the exact ID left the omitted job Running instead of Queued. Restoring the original check passed the regression. Production code and timeouts are unchanged. Validate with `dotnet test backend/tests/Tutti.Acceptance --filter FullyQualifiedName~LeaseTests` and `npm test`.

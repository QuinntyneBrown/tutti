# 267 — Restore peer eligibility when clock skew clears

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 0.5 day

## Goal

An otherwise ready worker could stay blocked after its clock recovers or become ready too early on a replay. Verify that only accepted traffic clears the skew block.

## Requirements

- [L2-012 AC4](../specs/L2.md) — Peer readiness after clock correction

## Design

- [Detailed design](../detailed-designs/mesh/replay-protection/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend regression coverage only, no UI change.
- [x] 4. N/A — backend regression coverage only, no UI change.
- [x] 5. N/A — backend regression coverage only, no UI change.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The guard already clears skew on acceptance. The new fake-clock test follows two workers through the guard, peer table and factory diagnostics. A replay leaves the first worker blocked. A fresh packet at the 120-second boundary restores only that worker. Production code and timeouts are unchanged.

Temporarily removing the guard’s flag removal produced `clock-skew` where the test expected `ready`. Restoring it passed the regression. Validate with `dotnet test backend/tests/Tutti.Acceptance --filter 'FullyQualifiedName~Clock_skew_recovery|FullyQualifiedName~ReplayProtectionTests'` and `npm test`.

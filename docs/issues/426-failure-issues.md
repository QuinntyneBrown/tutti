# 426 — File Tutti issues for failed jobs

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 2 days

## Goal

Collect failure information when a node fails a job and file a Tutti issue automatically. Let the owner create issues through https://tutti.local.

## Requirements

- [L2-334](../specs/L2.md#l2-334-job-failure-issues) — Job failure issues

## Design

- [Detailed design](../detailed-designs/observability/file-issues/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns N/A — API only
- [x] 4. HTML mocks N/A — no screen changes
- [x] 5. Design system N/A — no component changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing, and `npm test` green
- [x] 8. Requirement statuses, journeys and issue status updated and pushed to main

## Notes

Only a terminal failure warrants an issue. A requeue is still work in progress.

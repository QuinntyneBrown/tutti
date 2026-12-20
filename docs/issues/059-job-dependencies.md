# 059 — Job dependencies

**Status:** Completed · **Type:** Slice · **Journey:** J12 · **Effort:** 3.5 days

Epic: [058 — Pipelines](058-epic-pipelines.md)

## Goal

A job with dependencies waits as Blocked, is queued when all succeed, and is cancelled when one fails; unknown dependencies and cycles are refused.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-032](../specs/L2.md#l2-032-job-dependencies) — Job dependencies (AC1-AC4)

## Design

- [Job dependencies](../detailed-designs/pipelines/dependencies/README.md)

## Depends on

- [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md)
- [054 — Cancel jobs across the factory](054-cancel-jobs.md)

## Scope

- `dependsOn` validation (`unknown-dependency`, `dependency-cycle`).
- Reducer rules for Blocked → Queued and dependency-failed cancellation.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-032 AC1-AC4.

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

- No new ledger events: Blocked → Queued and dependency-failed cancellation are derived by the reducer from the dependencies' states; `job_dependencies` (migration 11) finds the jobs to re-project.
- The cancel dialog from 054 now names the Blocked jobs that will be cancelled too.
- Tests: `backend/tests/Tutti.Acceptance/DependenciesTests.cs`; `job-detail.spec.ts` "names the jobs that wait on it".

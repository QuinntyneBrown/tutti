# 013 — Deduplicate active jobs on one node

**Status:** Open · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

Posting a draft that matches a Blocked, Queued or Running job returns the existing job with `deduplicated: true` instead of starting a second agent run.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-021](../specs/L2.md#l2-021-deduplicate-active-jobs) — Deduplicate active jobs (AC1-AC2; AC3 lands with slice 046)

## Design

- Detailed design to write: `docs/detailed-designs/jobs/deduplication/README.md`

## Depends on

- [011 — Submit a job through the API](011-submit-a-job.md)

## Scope

- Deduplication identity from (`kind`, `dedupKey`) or (`kind`, repository, ref, prompt hash).
- Index for active-job lookups.

## Out of scope

- Two nodes accepting the same draft at once (slice 046).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-021 AC1-AC2.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

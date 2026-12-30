# 482 — Keep long paths usable in Windows job checkouts

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Allow agents to stage changes after a successful Windows checkout, even when a tracked path exceeds MAX_PATH.

## Requirements

- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace

## Design

- [Detailed design](../detailed-designs/agents/job-workspace/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A (worker only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (worker only) — HTML mocks match the design (UI)
- [x] 5. N/A (worker only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

M5 jobs 1589c28e, 54c468a2, d2176377 and c3907877 failed before the 0.1.364 deployment. At the M5 workspace depth, Git reported Filename too long for the scheduling diagrams at quinntyne 599d1c6. The clone override from 425 succeeded, but plain git add -A failed in that checkout. The old job summaries omitted the underlying Git error.

Both new acceptance cases failed first. All eight checkout acceptance cases then passed. The Windows integration test staged edits in branch and detached checkouts with global settings unchanged. Plain Git staging succeeded on the quinntyne reproduction. All 371 pre-push cases passed.

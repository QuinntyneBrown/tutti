# 062 — Output log and local output stream

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

Epic: [061 — Live job output](061-epic-live-output.md)

## Goal

Output of jobs on this computer is kept for 7 days, capped at 10 MiB per job, and streamed into the drawer with a **Jump to latest** button when the user has scrolled up.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-019](../specs/L2.md#l2-019-ledger-retention) — Ledger retention (AC2)
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC1-AC2 for jobs running on this node)

## Design

- Detailed design: [`docs/detailed-designs/output/local-output/README.md`](../detailed-designs/output/local-output/README.md)
- Mocks: `docs/mocks/dialogs/job-detail`

## Depends on

- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)
- [026 — Job detail drawer](026-job-detail-drawer.md)
- [017 — Redact credentials from output and logs](017-redact-credentials.md)

## Scope

- Ring-buffered output log with "Output truncated" marker.
- `GET /api/jobs/{id}/output` (SSE) and the output panel.

## Out of scope

- Remote output (slice 063).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-019 AC2; L2-038 AC1-AC2 locally.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — the JobDetailDrawer's output panel (timed lines, streaming cursor, **Jump to latest**) is the design; nothing new
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/dialogs/job-detail` already shows the streamed panel with times and **Jump to latest**; no change
- [x] 5. Design system updated (UI) — `output-log` already documents the panel; the `@tutti/components` `OutputLog` is used as it is
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: completed. Acceptance tests: `backend/tests/Tutti.Acceptance/OutputStreamTests.cs` (L2-038 AC1 locally: snapshot, a new line within 2 s, end; L2-019 AC2: 11 MiB of output leaves at most 10 MiB starting with "Output truncated"; 7-day retention) and `job-detail.spec.ts` (streamed lines with clock times, snapshot replaces, reopen when running again, marker in strong text). L2-038 AC2 (**Jump to latest**) is the `OutputLog` component's behaviour, covered by `output-log.spec.ts`.
- `GET /api/jobs/{id}/output` without `Accept: text/event-stream` still returns plain text, for scripts and the existing tests.
- A job running on a peer streams an empty snapshot and `end` until slice 063.

# 062 — Output log and local output stream

**Status:** Open · **Claimed by:** stream B · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

Epic: [061 — Live job output](061-epic-live-output.md)

## Goal

Output of jobs on this computer is kept for 7 days, capped at 10 MiB per job, and streamed into the drawer with a **Jump to latest** button when the user has scrolled up.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-019](../specs/L2.md#l2-019-ledger-retention) — Ledger retention (AC2)
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC1-AC2 for jobs running on this node)

## Design

- Detailed design to write: `docs/detailed-designs/output/local-output/README.md`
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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

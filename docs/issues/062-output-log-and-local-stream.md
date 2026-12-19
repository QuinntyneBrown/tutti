# 062 — Output log and local output stream

**Status:** Open · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

Epic: [061 — Live job output](061-epic-live-output.md)

## Goal

Output of jobs on this computer is kept for 7 days, capped at 10 MiB per job, and streamed into the drawer with a **Jump to latest** button when the user has scrolled up.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-016 — Ledger retention (AC2)
- L2-035 — Job detail page (AC1-AC2 for jobs running on this node)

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

- L2-016 AC2; L2-035 AC1-AC2 locally.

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

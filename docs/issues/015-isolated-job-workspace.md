# 015 — Isolated job workspace and repository checkout

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 3 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

Each job gets a fresh folder under `<data>/workspaces/<jobId>`, cloned at the requested ref with the user's own git credentials, and the folder is cleaned up later.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace (AC1-AC3)

## Design

- [Detailed design](../detailed-designs/agents/job-workspace/README.md)

## Depends on

- [008 — Test seams and the simulated network](008-test-seams-and-simulated-network.md)

## Scope

- `IWorkspaceProvider` real implementation with path containment checks.
- Shallow clone at ref through the user's `git`; failure summary "Repository checkout failed: …".
- Clean-up 24 h after the job ends, or at once when disk space is low.

## Out of scope

- Pushing a result branch (slice 018).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-029 AC1-AC3 using a local bare repository fixture.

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

- Real-git checks (branch, commit, missing ref against a local bare repository) are in `tests/Tutti.Integration/WorkspaceCheckoutTests.cs`, run with `TUTTI_INTEGRATION=1` (ADR-0002). `IWorkspaceProvider` gained `ListAsync`, and `IDiskSpace` is a new seam for the low-disk rule.

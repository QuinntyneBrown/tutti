# 195 — Check workflow readiness before dispatch

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Show which steps can run on which computers before starting a workflow.

## Requirements

- [L2-108](../specs/L2.md#l2-108-check-workflow-readiness-before-dispatch) — Check workflow readiness before dispatch
- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace
- [L2-049](../specs/L2.md#l2-049-owner-consent-to-run-work) — Owner consent to run work

## Design

- [Owner checks](../detailed-designs/observability/owner-checks/README.md)
- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mYZ4wPaMwAQLyUfnFhu3F5)
- [Responsive mocks](../mocks/pages/diagnostics/default.html)
- [Status rows](../design-system/patterns/data-tables-and-lists.html)

- [Detailed design](../detailed-designs/workflows/run-workflow/README.md)

## Acceptance criteria

1. Display the required agent selector and a per-step eligibility matrix. Distinguish paused, busy, offline, blocked by dependencies, missing tooling, repository access, workspace restrictions and unknown permissions.
2. Show how many jobs can start now and after predecessors complete. Explain when three online peers cannot all work in parallel. Offer local remediation and a recheck.
3. Verify no jobs, remote writes or consent changes occur during preview. Test a repository setup step followed by four independent tasks and a join.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [187 — Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md).

Dependencies — [188 — Explain why a computer cannot take work](188-factory-diagnostics.md), [194 — Enforce Codex-only execution across workflows](194-codex-only-workflows.md).

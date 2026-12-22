# 198 — Verify real work across three computers

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Run a small owner-initiated software check that proves each selected computer actually completed a job with the required agent.

## Requirements

- [L2-111](../specs/L2.md#l2-111-verify-real-work-across-three-computers) — Verify real work across three computers
- [L2-023](../specs/L2.md#l2-023-claim-protocol) — Claim protocol
- [L2-025](../specs/L2.md#l2-025-lease-and-job-heartbeat) — Lease and job heartbeat
- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics

## Design

- [Owner checks](../detailed-designs/observability/owner-checks/README.md)
- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mYZ4wPaMwAQLyUfnFhu3F5)
- [Responsive mocks](../mocks/pages/diagnostics/default.html)
- [Status rows](../design-system/patterns/data-tables-and-lists.html)

- [Detailed design](../detailed-designs/workflows/run-workflow/README.md)

## Acceptance criteria

1. Use isolated deterministic JavaScript build and test fixtures with no external publication. Reserve one check per selected node identity and show queued, claimed, started, passed, failed and cancelled separately.
2. Verify the actual executor, agent, result and duration. Never substitute another machine for a missing selection or count three jobs on one node as three participants.
3. Test a Mac and two Windows nodes with a paused worker, missing Codex, a mid-run dropout and a failed assertion. Retry only unresolved checks on request, keep prior evidence and give the owner a final per-node report.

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

Dependencies — [195 — Check workflow readiness before dispatch](195-workflow-preflight.md), [196 — Guide owners through verified repairs](196-recovery-console.md), [197 — Export a redacted troubleshooting timeline](197-recovery-audit.md), [199 — Require evidence before reporting a verification job passed](199-verification-evidence.md).

The automated mesh test runs three distinct node identities with isolated stores and simulated processes. It checks that a paused worker keeps its own job and that each computer runs exactly once. The physical acceptance run below confirms that three computers returned matching results in the same check.

On 2026-12-21 the pre-release Mac build passed its live check with Codex and all three JavaScript assertions in 11.8 seconds. The local export showed queued, claimed, started and succeeded events. A subsequent connection repair returned zero remote peers. No Windows result is inferred from that run.

## Physical verification

On 2026-12-21 at 20:39 Toronto time, a single verification request selected three workers on Tutti 0.1.101. Both Windows nodes initially reported a pause after starting, then advertised readiness over direct replies. All three advertised only Codex. Each completed its own fixture-v1 job with three passing assertions. The executor ID matched the selected identity on all three jobs.

| Worker | Duration | Assertions |
| --- | ---: | ---: |
| macOS | 18.3 s | 3/3 |
| Windows laptop | 28.8 s | 3/3 |
| Second Windows worker | 36.8 s | 3/3 |

Fault cases use controlled tests to avoid disrupting the live network. See [returning workers](200-paused-direct-worker.md) for the pause and direct-reply handling.

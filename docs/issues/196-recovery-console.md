# 196 — Guide owners through verified repairs

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Provide a troubleshooting view from Computers and job detail with an explanation, next action and verification result.

## Requirements

- [L2-109](../specs/L2.md#l2-109-guide-owners-through-verified-repairs) — Guide owners through verified repairs
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics
- [L2-024](../specs/L2.md#l2-024-node-accepting-controls) — Node accepting controls
- [L2-049](../specs/L2.md#l2-049-owner-consent-to-run-work) — Owner consent to run work
- [L2-047](../specs/L2.md#l2-047-local-api-protection) — Local API protection

## Design

- [Owner checks](../detailed-designs/observability/owner-checks/README.md)
- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mYZ4wPaMwAQLyUfnFhu3F5)
- [Responsive mocks](../mocks/pages/diagnostics/default.html)
- [Status rows](../design-system/patterns/data-tables-and-lists.html)

- [Detailed design](../detailed-designs/observability/health-and-metrics/README.md)

## Acceptance criteria

1. Show fresh evidence, last success, affected jobs, actions already attempted and the next retry time. Provide keyboard-accessible recheck, local repair and copyable remote instructions.
2. Automatically retry only safe probes and transient network repairs. Never unpause a node, change firewall rules, sign in, rotate keys, alter factory membership or interrupt running work automatically.
3. Test stale data, failed repair, cancellation and recovery on phone and desktop. A repair counts as successful only after a fresh check of the failing condition.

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

Dependencies — [190 — Restore discovery after Wi-Fi changes](190-mesh-recovery.md), [191 — Resume stalled ledger transfers](191-sync-recovery.md), [193 — Detect expired agent sign-in before claiming work](193-agent-readiness.md).

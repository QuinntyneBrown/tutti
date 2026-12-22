# 200 — Track paused workers during one-way discovery

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 1 day

## Goal

When a worker returns after deployment, keep the owner informed about discovery and consent independently. Resume monitoring automatically while preserving local control.

## Requirements

- [L2-109](../specs/L2.md#l2-109-guide-owners-through-verified-repairs) — Live readiness and local consent
- [L2-102](../specs/L2.md#l2-102-diagnose-one-way-discovery-and-blocked-replies) — Directional evidence

## Design

- [Owner checks](../detailed-designs/observability/owner-checks/README.md)
- [Factory troubleshooting](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mYZ4wPaMwAQLyUfnFhu3F5)
- [Computer rows](../mocks/pages/diagnostics/default.html)
- [Status rows](../design-system/patterns/data-tables-and-lists.html)

## Acceptance criteria

1. Show and copy the local Accept jobs instruction for a paused worker even when it replies only by direct UDP. Explain that direct contact works and multicast is unconfirmed.
2. Refresh the visible report automatically. Detect a newly discovered or resumed worker without manual rechecks, agent probes, consent changes or duplicate jobs. Retain the last snapshot with a stale warning on failure.
3. Preserve the selected identities. Never silently drop an absent worker and run a smaller verification.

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

Follow-up to [187](187-factory-troubleshooting.md). M5 reported a pause during deployment while only its direct replies reached the Mac.

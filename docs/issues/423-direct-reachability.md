# 423 — Direct reachability checks

**Status:** Open · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Check known computers over authenticated direct paths during discovery loss.

## Requirements

- [L2-332](../specs/L2.md#l2-332-direct-reachability-checks) — Direct reachability checks

## Design

[Detailed design](../detailed-designs/observability/factory-recovery/README.md)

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

## Notes

Part of [422](422-agent-operations.md). When multicast drops, send bounded direct announcements to known peers. Require fresh authenticated evidence. Report unknown or unreachable paths without creating work or assuming a timeout proves a computer has stopped.

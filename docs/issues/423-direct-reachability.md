# 423 — Direct reachability checks

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

## Goal

Check known computers over authenticated direct paths during discovery loss.

## Requirements

- [L2-332](../specs/L2.md#l2-332-direct-reachability-checks) — Direct reachability checks

## Design

[Detailed design](../detailed-designs/observability/factory-recovery/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A (no graphical interface change)
- [x] 4. HTML mocks match the design (UI) — N/A (no graphical interface change)
- [x] 5. Design system updated (UI) — N/A (no graphical interface change)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [422](422-agent-operations.md). When multicast drops, send bounded direct announcements to known peers. Require fresh authenticated evidence. Report unknown or unreachable paths without creating work or assuming a timeout proves a computer has stopped.

POST `/api/diagnostics/paths` with an owner session and CSRF token. Up to 32 previously authenticated peers, oldest first, three attempts over 2.8 seconds, one check per 10 seconds. Mesh type 4 carries a request ID and reply flag. Only the expected peer can confirm that request in the active membership. Both sides exchange regular announcements for readiness and ledger repair. Older peers ignore type 4. A missing reply is unconfirmed, including a peer on an older version. This cannot bridge a complete partition or locate an unknown address.

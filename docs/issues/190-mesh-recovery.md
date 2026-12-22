# 190 — Restore discovery after Wi-Fi changes

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 2 days

## Goal

Recover from stale multicast membership and one-way Wi-Fi without rejoining the factory.

## Requirements

- [L2-103](../specs/L2.md#l2-103-restore-discovery-after-wi-fi-changes) — Restore discovery after Wi-Fi changes
- [L2-044](../specs/L2.md#l2-044-interface-changes-sleep-and-wake) — Interface changes, sleep and wake
- [L2-008](../specs/L2.md#l2-008-multicast-presence-announcements) — Multicast presence announcements
- [L2-045](../specs/L2.md#l2-045-packet-loss-tolerance) — Packet-loss tolerance

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/mesh/presence/README.md)

## Acceptance criteria

1. On confirmed interface change or repeated missed presence, reselect eligible interfaces, renew membership and request authenticated presence. Reuse the direct reply from 186.
2. Use jitter, a bounded attempt budget and cooldown. Stop on isolation or leave. Preserve pauses, jobs, credentials and the selected network.
3. Verify recovery on wake, address change and asymmetric loss. Persistent failure must stop retrying rapidly and surface the next check.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 4. HTML mocks match the design (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 5. Design system updated (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [187 — Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md).

Dependencies — [189 — Diagnose one-way discovery and blocked replies](189-mesh-path-check.md).

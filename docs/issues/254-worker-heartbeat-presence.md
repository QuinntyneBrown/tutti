# 254 — Show active workers when peer announcements go quiet

**Status:** Completed · **Type:** Slice · **Journey:** J13 · **Effort:** 1 day

## Goal

Keep the Computers panel accurate when a worker sends job heartbeats but misses presence announcements. Recover discovery even when another computer is online.

## Requirements

- [L2-009 AC4–5](../specs/L2.md#l2-009-peer-liveness) — active workers and expiry
- [L2-103 AC4](../specs/L2.md#l2-103-restore-discovery-after-wi-fi-changes) — partial discovery loss

## Design

[Presence](../detailed-designs/mesh/presence/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — existing UI states. Magic Patterns design confirmed (UI)
- [x] 4. N/A — existing UI states. HTML mocks match the design (UI)
- [x] 5. N/A — existing UI states. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The Mac last saw LAPTOP-C0RT0N4M announce at 19:12:40 EST on 22 December 2026. At 19:45:37, its active job had a heartbeat only four seconds old. M5 remained visible. Steps 3–5 are N/A because the server supplies the existing Running, suspect and Offline states without changing screens or controls.

The three-node regression reproduced an offline row despite an active worker. It now verifies the peer and diagnostics APIs, recovery with a healthy sibling, heartbeat expiry, delayed events, explicit leave and return. A second regression covers simultaneous runs, completion, reassignment and membership changes. All 36 focused tests passed.

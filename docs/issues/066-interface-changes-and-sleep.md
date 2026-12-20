# 066 — Interface changes, sleep and wake

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

Epic: [064 — Network resilience](064-epic-network-resilience.md)

## Goal

After a Wi-Fi change or waking from sleep the node rebinds, rejoins the group and announces within 5 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-044](../specs/L2.md#l2-044-interface-changes-sleep-and-wake) — Interface changes, sleep and wake (AC1-AC2)

## Design

- Detailed design to write: `docs/detailed-designs/resilience/network-changes/README.md`

## Depends on

- [031 — UDP multicast transport and interface selection](031-udp-transport-and-interfaces.md)
- [056 — Lease, heartbeat and requeue](056-lease-and-heartbeat.md)

## Scope

- `NetworkChange` and power-resume watchers behind an interface; immediate `Announce`.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-044 AC1-AC2 with fake watchers; one manual check recorded.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

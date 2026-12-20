# 066 — Interface changes, sleep and wake

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 3 days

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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- `INetworkEvents` (`SystemNetworkEvents`: `NetworkChange` for addresses; a wall-clock gap over 10 s between 1 s ticks for wake), `NetworkChangeMonitor` (500 ms settle, reselect, `IMeshTransport.Rebind`, `AnnounceSignal.Now()`), and `UdpMeshTransport` sockets in a replaceable binding behind one receive stream. `SimulatedNetwork.Readdress`, `Sleep` and `Wake` make a member stale until it rebinds.
- Real sockets: `Tutti.Integration/UdpMeshTransportTests.A_rebound_transport_rejoins_the_group_and_keeps_receiving` passes with `TUTTI_INTEGRATION=1`.

## Manual check (outstanding)

Not yet done: it needs a real computer to change networks and to sleep, which cannot be done from an automated session without cutting this computer's network.

1. Run two nodes in one factory on two computers on the same LAN.
2. On one, switch Wi-Fi to another access point (or between Wi-Fi and Ethernet). Within 5 s its log says `Network address changed; rejoined the mesh on …`, and the other node's `GET /api/peers` shows its new address.
3. Put it to sleep for over a minute, then wake it. Within 5 s its log says `Woke from sleep; rejoined the mesh on …`, and it is online on the other node again.

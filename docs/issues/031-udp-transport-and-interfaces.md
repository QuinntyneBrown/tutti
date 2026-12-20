# 031 — UDP multicast transport and interface selection

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

The real `IMeshTransport` joins the multicast group on the right interfaces and sends unicast datagrams, choosing Wi-Fi over Docker and VPN adapters.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-010](../specs/L2.md#l2-010-network-interface-selection) — Network interface selection (AC1-AC2)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/udp-transport/README.md`

## Depends on

- [029 — Message envelope and AEAD encryption](029-message-envelope-and-encryption.md)

## Scope

- Multicast `239.255.77.77:47700`, TTL 1; unicast `47701`.
- Interface filter (up, non-loopback, multicast, IPv4, not virtual) and `Tutti:Mesh:Interface` override.
- One manual two-machine check recorded in the issue; automated tests use a loopback socket test marked as integration.

## Out of scope

- Rebinding on network change (slice 066).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-010 AC1-AC2 with a fake interface enumerator.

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

- New seam `INetworkInterfaces` (real: `SystemNetworkInterfaces`; fake: `FakeNetworkInterfaces`, default one Wi-Fi interface).
- `GET /api/health` reports `mesh: { mode, interfaces, error }`; `isolated` and `interface-not-found` make the node `degraded`, never `unhealthy`.
- Multicast is sent from the unicast socket, so a datagram's source port is the sender's unicast port.
- Socket test: `UdpMeshTransportTests` on loopback, run with `TUTTI_INTEGRATION=1` (passed on Windows 11, 2026-12-19).
- Single-machine check, 2026-12-19, Windows 11 laptop: the node chose `Wi-Fi (10.0.0.73)` and reported `connected`.
- **Two-computer manual check: still to do.** It needs a person with two computers on the same Wi-Fi network. Each node must receive the other's multicast. Record the result here.

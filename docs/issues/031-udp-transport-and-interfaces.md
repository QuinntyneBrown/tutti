# 031 — UDP multicast transport and interface selection

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

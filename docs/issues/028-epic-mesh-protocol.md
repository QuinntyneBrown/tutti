# 028 — Epic: Mesh protocol

**Status:** Completed · **Type:** Epic · **Journey:** J03 · **Effort:** 23 days

## Goal

An authenticated, encrypted, versioned UDP protocol between nodes: multicast presence, replay protection, reliable directed messages and chunked transfers, hardened against hostile input. Risk-first: build and prove it in the simulated network before the real socket.

Journeys served: J03, J13.

## Slices

Tick a slice when its issue is Completed. Each slice is no more than 4 days.

- [x] [029 — Message envelope and AEAD encryption](029-message-envelope-and-encryption.md) — 3 days
- [x] [030 — Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md) — 3 days
- [x] [031 — UDP multicast transport and interface selection](031-udp-transport-and-interfaces.md) — 3 days
- [x] [032 — Presence announcements and peer liveness](032-presence-and-liveness.md) — 3 days
- [x] [033 — Protocol versioning and incompatible peers](033-protocol-versioning.md) — 1.5 days
- [x] [034 — Reliable directed messages](034-reliable-directed-messages.md) — 3 days
- [x] [035 — Chunked payload transfer](035-chunked-transfers.md) — 3.5 days
- [x] [036 — Peer input hardening](036-peer-input-hardening.md) — 3 days

## Done when

Every slice above is Completed, and the journeys it serves are updated in [journeys.md](../journeys.md).

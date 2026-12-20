# 029 — Message envelope and AEAD encryption

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

Every datagram uses the `TUTI` envelope, fits in 1200 bytes and is sealed with a key derived from the factory secret, so tampered or foreign datagrams are rejected before the application sees them.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-011](../specs/L2.md#l2-011-message-envelope-and-encryption) — Message envelope and encryption (AC1-AC4)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/message-envelope/README.md`

## Depends on

- [008 — Test seams and the simulated network](008-test-seams-and-simulated-network.md)

## Scope

- Binary codec for the header and message types; AES-GCM (or ChaCha20-Poly1305) with header as associated data.
- Key derivation with HKDF from the factory secret.
- `mesh_rejected_total{reason}` counter.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-011 AC1-AC4, including a bit-flip test over every header byte.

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

- L2-011 AC2 now covers every bit after the magic; a changed bit in the magic is AC3 (`bad-magic`, no decryption).
- A datagram from another factory fails authentication (its key differs), so there is no separate factory-ID check.
- The codec is not yet wired into `NodeApp`: presence (032) and factory creation (038) will build it from the factory secret.

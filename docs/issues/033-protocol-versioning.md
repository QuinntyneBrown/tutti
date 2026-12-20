# 033 — Protocol versioning and incompatible peers

**Status:** Completed · **Type:** Slice · **Journey:** J13 · **Effort:** 1.5 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

A node on another major protocol version is shown as incompatible with its version and is never offered or given work; unknown message types are ignored quietly.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-013](../specs/L2.md#l2-013-protocol-versioning) — Protocol versioning (AC1-AC2)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/protocol-versioning/README.md`

## Depends on

- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)

## Scope

- Version check before decryption of the body; `incompatible` peer status.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-013 AC1-AC2.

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

- L2-011 AC2 now excludes the version byte: a changed version is `incompatible-version`, checked before decryption.
- The first 38 bytes of the envelope are a stable prefix in every version.
- A different-version datagram is unauthenticated, so it cannot turn an `online` or `suspect` peer `incompatible`.

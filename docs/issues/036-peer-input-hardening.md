# 036 — Peer input hardening

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

No datagram, however malformed or frequent, can crash the receive loop, allocate more than 64 KiB, or bypass the job field limits.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-046](../specs/L2.md#l2-046-peer-input-hardening) — Peer input hardening (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/input-hardening/README.md`

## Depends on

- [035 — Chunked payload transfer](035-chunked-transfers.md)

## Scope

- Length-checked decoders, enum validation, per-peer token bucket (200/s).
- Fuzz harness of 1,000,000 random and mutated datagrams (runs in a long test category, sampled in `npm test`).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-046 AC1-AC3.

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

- Fuzzing found that refused transfer IDs were remembered without bound (one datagram allocated 212 KB on a dictionary resize). They are now capped at 1024, and open transfers at 256.
- Incoming transfers hold only arrived chunks; the payload is assembled once all are in.
- Full fuzz run: `TUTTI_LONG=1 dotnet test --filter Fuzzed` — 1,000,000 datagrams, passed on 2026-12-19 (Windows 11), worst case under 64 KiB. `npm test` runs 100,000.
- `RemoteEventGate.Admit` is the entry point for peer ledger events; replication (044) must use it.

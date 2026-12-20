# 035 — Chunked payload transfer

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 3.5 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

Prompts, results, ledger batches and output larger than a datagram are sent as checked transfers that survive 10 % loss and cannot exhaust memory.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-015](../specs/L2.md#l2-015-chunked-payload-transfer) — Chunked payload transfer (AC1-AC4)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/chunked-transfer/README.md`

## Depends on

- [034 — Reliable directed messages](034-reliable-directed-messages.md)

## Scope

- Transfer header with ID, chunk count and SHA-256; 1000-byte chunks; `Nack` for missing chunks.
- 4 MiB cap, 30 s timeout, single full retry on hash mismatch.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-015 AC1-AC4.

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

- Every chunk carries the full transfer header, so any chunk opens the transfer; the header is validated before the buffer is reserved.
- The receiver confirms with a directed `TransferComplete`; the sender probes with its last chunk after 500 ms of silence.
- `TransferService` is per membership, reachable as `MeshSession.Current.Transfers`.

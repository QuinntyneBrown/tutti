# 045 — Anti-entropy reconciliation

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 4 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

A node that missed events, through loss or being offline, finds the gap from peers' announcement digests and fetches it, converging within 10 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-017](../specs/L2.md#l2-017-anti-entropy-reconciliation) — Anti-entropy reconciliation (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/ledger/anti-entropy/README.md`

## Depends on

- [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md)

## Scope

- Per-origin contiguous high-water digest in `Announce`.
- `EventsRequest` served in batches of at most 1000 events as transfers.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-017 AC1-AC3.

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

- `AntiEntropy` hosted service: `Gaps` (digest comparison), `Split` (at most 1000 events and 1 MiB per batch), one open request per origin for 5 s, serving at most 10,000 events per request as `LedgerBatch` transfers. `LedgerStore.Digest()` (cached until the next write) and `Range()`. `Announce` carries up to 20 digest entries, rotating when there are more. Presence now also passes `Announce` to the session's broadcast listeners.
- Received batches go through the existing `LedgerReplicator` path, so they pass `RemoteEventGate` (L2-046).

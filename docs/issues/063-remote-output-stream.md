# 063 — Stream output from remote computers

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 3.5 days

Epic: [061 — Live job output](061-epic-live-output.md)

## Goal

Opening a job that runs on a peer shows its new output within 2 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC1 for jobs running on a peer)

## Design

- Detailed design: [`docs/detailed-designs/output/remote-output/README.md`](../detailed-designs/output/remote-output/README.md)

## Depends on

- [062 — Output log and local output stream](062-output-log-and-local-stream.md)
- [035 — Chunked payload transfer](035-chunked-transfers.md)

## Scope

- `SubscribeOutput` directed message, chunked output frames, subscription lease and unsubscribe on close.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-038 AC1 across two simulated nodes.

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

- 2026-12-19: completed. Acceptance tests: `backend/tests/Tutti.Acceptance/RemoteOutputTests.cs` across two simulated nodes (L2-038 AC1: snapshot, a new line within 2 s of node time, end; closing the stream unsubscribes; a subscription lapses within its 15 s lease when renewals stop). The first test failed with `404` before the remote branch existed. Unit tests: `backend/tests/Tutti.Node.Tests/RemoteOutputCodecTests.cs`.
- New directed message types 30 (`SubscribeOutput`) and 31 (`UnsubscribeOutput`); output frames are JSON in `TransferKind.Output` transfers.
- `MeshSession` gained a `Changed` event so services can attach to each membership's messenger and transfers without touching `PresenceService`.
- Until ledger replication (044) a job created on a peer is not in this node's ledger, so the drawer cannot open it yet; the API already streams it.

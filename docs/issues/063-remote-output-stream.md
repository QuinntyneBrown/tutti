# 063 — Stream output from remote computers

**Status:** Open · **Claimed by:** stream C · **Type:** Slice · **Journey:** J10 · **Effort:** 3.5 days

Epic: [061 — Live job output](061-epic-live-output.md)

## Goal

Opening a job that runs on a peer shows its new output within 2 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC1 for jobs running on a peer)

## Design

- Detailed design to write: `docs/detailed-designs/output/remote-output/README.md`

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

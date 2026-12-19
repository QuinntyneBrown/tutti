# 044 — Replicate ledger events over the mesh

**Status:** Open · **Type:** Slice · **Journey:** J07 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Each new ledger event is written locally and then multicast, so a job created on one node is visible on every online peer within 1 s.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-017 — Submit a job (AC1 propagation)
- L2-030 — Real-time event stream (AC1 for peer changes)

## Design

- Detailed design to write: `docs/detailed-designs/ledger/replication/README.md`

## Depends on

- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)
- [035 — Chunked payload transfer](035-chunked-transfers.md)
- [011 — Submit a job through the API](011-submit-a-job.md)

## Scope

- Event multicast (chunked when large), validation on receipt, idempotent apply.
- SSE scopes raised for remote events.

## Out of scope

- Repair of lost events (slice 045).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-017 AC1 across 3 simulated nodes; L2-030 AC1 for a peer-created job.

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

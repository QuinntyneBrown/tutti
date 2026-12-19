# 054 — Cancel jobs across the factory

**Status:** Open · **Type:** Slice · **Journey:** J11 · **Effort:** 3.5 days

Epic: [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md)

## Goal

Cancelling a queued or running job from any node stops it everywhere within 7 s and leaves no agent process behind.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-024 — Cancel and retry (AC1, AC2, AC4)
- L2-035 — Job detail page (AC5)

## Design

- Detailed design to write: `docs/detailed-designs/lifecycle/cancel/README.md`
- Mocks: `docs/mocks/dialogs/cancel-job`
- Mocks: `docs/mocks/dialogs/job-detail (cancelling state)`

## Depends on

- [050 — Claim protocol](050-claim-protocol.md)
- [026 — Job detail drawer](026-job-detail-drawer.md)

## Scope

- `POST /api/jobs/{id}/cancel`; `CancelRequest` to the running node; graceful then forced process-tree kill after 5 s.
- Cancel dialog (default, busy, failed) and drawer button.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-024 AC1, AC2, AC4; L2-035 AC5.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

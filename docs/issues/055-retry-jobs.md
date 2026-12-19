# 055 — Retry failed and cancelled jobs

**Status:** Open · **Type:** Slice · **Journey:** J11 · **Effort:** 1.5 days

Epic: [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md)

## Goal

A failed or cancelled job can be rerun as a new job linked to the original with `retryOf`.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-024 — Cancel and retry (AC3)
- L2-035 — Job detail page (AC3)

## Design

- Detailed design to write: `docs/detailed-designs/lifecycle/retry/README.md`

## Depends on

- [054 — Cancel jobs across the factory](054-cancel-jobs.md)

## Scope

- `POST /api/jobs/{id}/retry`; Retry button and toast.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-024 AC3; L2-035 AC3 for Retry visibility.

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

# 027 — Job toasts

**Status:** Open · **Claimed by:** stream C · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

Job started, succeeded, failed and cancelled events raise toasts that stack, offer an action to open the job, and are announced politely at most every 2 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (AC3: polite announcements, batched)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/job-toasts/README.md`
- Mocks: `docs/mocks/notifications/job-toast`

## Depends on

- [022 — Client real-time service and stores](022-client-realtime-service.md)

## Scope

- Toast service and stack from the design system; info, success, warning, danger, with-action and stacked states.
- Live region batching.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Toasts appear for status transitions from the store; L2-056 AC3 batching.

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

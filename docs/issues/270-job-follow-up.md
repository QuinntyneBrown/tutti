# 270 — Create a follow-up from job detail

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

## Goal

Owners can create a job from the current job page and choose which outcome releases it.

## Requirements

- [L2-255](../specs/L2.md#l2-255-job-follow-up) — Create a follow-up from job detail

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V)
- [Mocks](../mocks/pages/job/job-follow-up.html) and [form pattern](../design-system/patterns/forms.html)

- [Detailed design](../detailed-designs/web-ui/job-follow-up/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Create a follow-up twice on the same source to give success and failure different tasks. Choosing either creates one job that handles both outcomes.

# 386 — Filter Activity by computer

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 1 day

## Goal

Open Activity on this computer’s jobs and switch to a peer or the whole factory without changing Jobs.

## Requirements

- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — AC6 and AC11

## Design

[Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) · [Interactive mock](../mocks/pages/factory/default.html) · [Loading](../mocks/pages/factory/loading.html) · [Empty](../mocks/pages/factory/empty.html) · [Activity feed](../design-system/components/activity-feed.html)

- [Detailed design](../detailed-designs/web-ui/job-board/README.md)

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

Group events by the job’s assigned computer.

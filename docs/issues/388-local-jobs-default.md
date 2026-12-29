# 388 — Default Jobs to this computer

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 1 day

## Goal

Show jobs assigned to this computer on entry. Preserve explicit filter choices in links.

## Requirements

- [L2-262](../specs/L2.md#l2-262-failed-tab-computer-filter-and-clean-computers-panel) — AC2 and AC3

## Design

[Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) · [Interactive mock](../mocks/pages/factory/default.html) · [Loading](../mocks/pages/factory/loading.html) · [Empty](../mocks/pages/factory/empty.html) · [Job filters](../design-system/components/toolbar.html)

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

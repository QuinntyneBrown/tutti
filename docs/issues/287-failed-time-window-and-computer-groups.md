# 287 — Filter failed jobs by time window and by this or other computers

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 1.5 days

## Goal

On `/jobs?status=failed`, owners can optionally narrow failures to a recent time window, such as the last 15 or 30 minutes. They can also show only jobs from this computer, from other computers, or marked **This computer only**.

## Requirements

- [L2-264](../specs/L2.md#l2-264-failed-time-window-and-computer-groups) — Failed time window and computer groups
- [L2-262](../specs/L2.md#l2-262-failed-tab-computer-filter-and-clean-computers-panel) — Failed tab, computer filter and clean Computers panel
- [L2-260](../specs/L2.md#l2-260-this-computer-only) — This computer only

## Design

- [Magic Patterns · Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) (Failed tab, Computer and Failed within filters)
- [Failed tab mock](../mocks/pages/factory/failed.html), [Failed within mock](../mocks/pages/factory/failed-window.html), [Failed within no-results mock](../mocks/pages/factory/failed-window-no-results.html)
- [Job filters](../design-system/components/toolbar.html)
- [Detailed design — Job board](../detailed-designs/web-ui/job-board/README.md)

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

Owner request: "On https://tutti.local/jobs?status=failed, user shall be able to optionally specifiy a time window. Failures in the last 15 min, 30 min, etc... Also, this machine, other machine, this machine only job..."

Decisions:
- The time window shows only on the **Failed** tab and is off (`any time`) by default. It counts from when the job failed, not when it was queued.
- "Machine" reads **computer**, Tutti's word. The three choices join the existing **Computer** filter, so they work on every tab.
- "This machine only job" means a job submitted with **This computer only** (L2-260).

Verification:
- **Design:** the Magic Patterns Factory screen gained the Failed tab and Computer filter it was missing since 283, plus Failed within, with `failed`, `failed-window` and `failed-window-no-results` states. Mocks: 351, 0 errors. Design system: 126 pages, 0 errors; contrast 158 passed. Checked dark and light, phone and desktop.
- **Tests:** the new backend (6), Angular (4) and browser (5) cases cover the criteria. The backend and Angular cases were seen failing first.
- **Also fixed:** opening a link with a computer already chosen asked the server for that computer's jobs twice.
- **Seen, not changed:** `e2e/agent-timeout.spec.ts:93` (284) fails its axe contrast check here with and without this change. It is not part of `npm test`.

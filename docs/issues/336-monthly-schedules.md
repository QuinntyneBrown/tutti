# 336 — Repeat a schedule every month

**Status:** Open · **Type:** Slice · **Journey:** J26 · **Effort:** 2 days

## Goal

The owner schedules a workflow for the first of every month, or the first Monday, and it stays on that day.

## Requirements

- To be added (L2-NNN)
- [L2-099](../specs/L2.md#l2-099-scheduled-launches) — Scheduled launches
- [L2-100](../specs/L2.md#l2-100-schedule-controls) — Schedule controls

## Design

- [Schedule work](../detailed-designs/scheduling/schedule-work/README.md) and [Schedule controls](../detailed-designs/scheduling/schedule-controls/README.md) — to be updated

## Today

A schedule runs once, hourly, weekly or after a fixed number of seconds. An interval of 30 days drifts away from the first of the month.

## Acceptance criteria

1. **Repeat** also offers **Monthly**, by date (the 1st) or by weekday (the first Monday), taken from the start date. The dialog shows the next three times before saving.
2. Given the 29th, 30th or 31st, a shorter month uses its last day. Given a fifth weekday, a month without one uses the last. The dialog says so.
3. Local time stays the same when daylight saving changes, with the rules of L2-099 for times that don't exist or occur twice.
4. After downtime over several months, the work starts at most once and the next date is right. A month is skipped while earlier work is active or awaits review.
5. The schedule list and the owner API show and accept the monthly rule. Conflicting rules get `400`. Existing schedules are unchanged after the update.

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

## Notes

- Parent epic [332 — Keep code lean with cleanup runs](332-epic-code-cleanup.md).
- From the video at [7:22](https://www.youtube.com/watch?v=EFejzwBLAVo&t=442s): the audit runs at the start of every month, or around events when new platform versions are announced.
- Runs around an event need nothing new: add a schedule that runs once on that date.

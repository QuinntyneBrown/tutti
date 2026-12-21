# 184 — Schedule work from Jobs and Workflows

**Status:** Completed · **Type:** Slice · **Journey:** J26 · **Effort:** 3 days

## Goal

Choose a start time and recurrence in the app, review upcoming launches and stop a schedule from a phone or desktop.

## Requirements

- [L2-100](../specs/L2.md#l2-100-schedule-controls) — Schedule controls

## Design

- [Schedule work in Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=u8LuaoRpyWgq6iZNLSGVM3)
- [New job](../mocks/dialogs/new-job/schedule-once.html), [workflow draft](../mocks/pages/workflows/schedule-weekly.html), [input review](../mocks/pages/workflows/schedule-review.html) and [pending schedules](../mocks/dialogs/schedules/default.html)
- [Schedule for later](../design-system/patterns/forms.html#schedule) and [native date and time controls](../design-system/components/text-field.html#date-time)
- [Detailed design](../detailed-designs/scheduling/schedule-controls/README.md)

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

Part of [182](182-scheduled-work.md). Depends on [183](183-schedule-api.md).

The existing Jobs filter strip holds Schedules so the page header still fits narrow screens. The workflow editor keeps its action in the header. The phone dialog uses Tutti’s full-height layout. The design shows representative prompts and rows. The mocks use the existing factory and workflow examples. Native date and time formatting follows the device.

Playwright first failed on the missing switch and Schedules button. The confirmation tests then caught lost focus after deletion. Coverage includes a December 25 launch, hourly retry, weekly input review, missing local time, loop conflicts and schedule management at phone and desktop widths.

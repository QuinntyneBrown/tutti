# 160 — Make manual job titles optional

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

## Goal

Let people turn off manual titles in New job. Hide the Title field and generate a title locally from the prompt, showing whether the browser Prompt API was used.

## Requirements

- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog
- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submitted job shape

## Design

- [Magic Patterns · Factory, NewJobDialog](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK)
- [Manual](../mocks/dialogs/new-job/default.html), [automatic](../mocks/dialogs/new-job/automatic.html), [fallback](../mocks/dialogs/new-job/fallback.html) and [confirmation](../mocks/notifications/job-toast/with-action.html)
- [Setting row](../design-system/components/settings-parts.html)
- [Detailed design](../detailed-designs/web-ui/new-job-dialog/README.md)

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

Manual entry was on by default in this release. [161](161-simplify-new-job.md) changes the default and moves the switch to Settings. The job API still receives a nonempty title.

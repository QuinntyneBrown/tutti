# 163 — Infer job kind from the prompt

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

## Goal

Let people submit just a prompt. Infer the job kind in the browser unless the user opts into choosing it in Settings.

## Requirements

- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer

## Design

- [Magic Patterns · Factory, NewJobDialog and SettingsDrawer](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK)
- [Settings](../mocks/dialogs/node-settings/default.html), [automatic](../mocks/dialogs/new-job/default.html), [manual kind](../mocks/dialogs/new-job/automatic.html), [manual title](../mocks/dialogs/new-job/manual.html) and [both manual](../mocks/dialogs/new-job/invalid.html)
- [Settings parts](../design-system/components/settings-parts.html)
- [Settings drawer](../detailed-designs/web-ui/settings-drawer/README.md)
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

Extend [161](161-simplify-new-job.md). Keep the six existing job kinds and the job API unchanged.

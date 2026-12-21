# 161 — Collapse optional job fields and move manual titles to Settings

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 1.5 days

## Goal

Show only required fields when New job opens. Generate titles by default and let the owner opt into manual titles in Settings.

## Requirements

- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog
- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer

## Design

- [Magic Patterns · Factory, NewJobDialog and SettingsDrawer](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK)
- [Collapsed](../mocks/dialogs/new-job/default.html), [expanded](../mocks/dialogs/new-job/expanded.html), [manual](../mocks/dialogs/new-job/manual.html) and [Settings](../mocks/dialogs/node-settings/default.html)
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

Keep the saved browser preference and automatic title sources from [160](160-automatic-job-titles.md).

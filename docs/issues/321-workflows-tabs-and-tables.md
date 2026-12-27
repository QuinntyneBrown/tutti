# 321 — Find workflows and runs in tabs and tables

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

The Workflows page has tabs for runs, templates, schedules and unattended work. Runs and templates are tables that the owner can search, filter, sort and page through. Part of [320](320-epic-clearer-workflows-page.md).

## Requirements

- [L2-293](../specs/L2.md) — Workflows page: tabs and tables

## Design

- [Exploration 2, Tabs and table](../design-explorations/workflows-page/2-tabs-and-table.html)
- [Magic Patterns: Workflows page · 320](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nwPzdqd63G7hqkhCLBuazP)
- [Mocks](../mocks/pages/workflows-page/default.html)
- Design system: [Run status](../design-system/components/run-status.html), [Sort header](../design-system/components/sort-header.html), [Tabs](../design-system/components/tabs.html), [Table](../design-system/components/table.html)
- [Detailed design](../detailed-designs/web-ui/workflows-page/README.md)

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

Uses only data that the node already gives. Duration, progress and reasons come with [322](322-workflow-run-facts.md).

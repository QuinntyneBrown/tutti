# 181 — Upload and download workflows

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Download a workflow, including its prompts, parameters and connections, and open the file as a fresh draft on another Tutti computer. Keep the two existing reusable workflows in the repository.

## Requirements

- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Portable workflow definitions

## Design

- [Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB) in Tutti App, including the nine states beginning with `file-`
- [List](../mocks/pages/workflows-page/templates.html), [uploaded draft](../mocks/pages/workflows/file-draft.html) and [run](../mocks/pages/workflows/finished.html)
- [Workflow files](../design-system/patterns/data-tables-and-lists.html#workflow-files)
- [Detailed design](../detailed-designs/workflows/workflow-files/README.md)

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

The [shared workflows](https://github.com/QuinntyneBrown/tutti/tree/main/docs/workflows) match the two templates on the node except for the household postal code. The local default is unchanged. Past runs and their artifacts stay on the node.

The mock gallery simulates the native file chooser and browser download. The review notice and paired row actions reuse the existing tokens. Playwright checked 592 workflow layouts and 28 design system layouts. The checks covered 193 mocks, 96 design system pages and 156 contrast pairs.

The first acceptance tests failed on missing routes and controls. Further tests caught duplicate fields, oversized attachments, launch values in generated titles, a wrapped template name and an offscreen card after resizing. The final checks include scheduled repeats, owner access, duplicate names, retry, keyboard and touch input, and accessibility in both themes.

Playwright opened both files against the production build on an isolated node. Downloads from the uploaded drafts, saved templates and reopened editors matched the original JSON. Neither workflow ran. A separate test ran one synthetic job, downloaded its workflow and reopened the original prompt without the supplied value.

With integration enabled, `npm test` passed 104 tooling, 720 .NET, 657 Angular and 167 browser tests. Fourteen Windows-specific tests were skipped on macOS. One UDP rejoin test timed out on the first run. All three UDP tests passed in five isolated runs and the full suite passed on rerun.

# 169 — Parameterize workflow templates and jobs

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Define reusable parameters for a workflow template and for individual jobs. Choose values each time the template runs without changing the saved template.

## Requirements

- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Workflow parameters

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Editor](../mocks/pages/workflows/parameters.html), [Run dialog](../mocks/pages/workflows/parameters-run.html), [Preview](../mocks/pages/workflows/parameters-preview.html), [Retry](../mocks/pages/workflows/parameters-error.html)
- [Forms](../design-system/patterns/forms.html), [Dialog](../design-system/components/dialog.html)
- [Detailed design](../detailed-designs/workflows/workflow-parameters/README.md)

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

Builds on [166 — Save and reuse workflow templates](166-workflow-templates.md). Templates and jobs may each have zero or more parameters. Preserve the existing one-click run when there are none.

The two collapsed editors keep parameters optional. A workflow name inserts `{{project}}` and a local name inserts `{{job.format}}`. Valid renames update the matching prompts. When starting, each field needs a value and can start with its saved default. The preview shows the exact prompt for each card. Entered values are ordinary job content and can be visible to peers. Loops reuse those values. Use as draft restores the original prompts and defaults.

The mock and app use Tutti’s full-height dialog below 640 px for small screens. This intentionally differs from the centered phone panel illustrated in Magic Patterns and keeps the actions within reach while the body scrolls.

Verified independent scopes, malformed input, literal substitutions, retries, the 65,536-character boundary, persisted definitions and loop restarts. Browser checks include keyboard focus, touch and accessibility in both themes at 320 px. A production Chrome check used a real isolated node and a test agent to save and reopen a template, cancel a launch, complete two linked jobs and rerun from a phone layout with different values. The browser tests simulate Prompt API inference. Chrome used the local fallback. A strict TypeScript check of the workflow browser tests also caught two typing issues in the shared waiting-job fixture. Its test data stays the same.

All suites passed with `TUTTI_INTEGRATION=1 npm test`. 1,584 tests passed and 14 Windows-only checks were skipped on macOS.

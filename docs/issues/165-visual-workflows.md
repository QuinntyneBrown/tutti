# 165 — Build and run a visual workflow

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

Epic [164 — Workflows](164-epic-workflows.md)

## Goal

Compose jobs on a canvas, connect them in dependency order and run them together. Name the workflow automatically using the same browser model and manual preference as a job.

## Requirements

- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [List](../mocks/pages/workflows-page/default.html), [editor](../mocks/pages/workflows/default.html), [run](../mocks/pages/workflows/running.html)
- [Cards](../design-system/components/card.html), [inspector](../design-system/patterns/forms.html)
- [Detailed design](../detailed-designs/workflows/run-workflow/README.md)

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

Reuse the factory job ledger, status pages and dependency rules in [058](058-epic-pipelines.md). Include an alternative to dragging.

The canvas uses stronger port contrast for visibility in both themes. The list displays each start time in the owner's locale. On submission the confirmation toast indicates whether the model, local fallback or both were used. Reopening a run brings the selected card into view without changing saved coordinates.

Acceptance tests cover owner access, invalid graphs, rollback, retries across restarts, worker dependencies, editing by pointer and keyboard, touch layouts and accessibility. A separate browser check ran the built app against an isolated node with a test agent. The browser model was simulated in the automated tests.

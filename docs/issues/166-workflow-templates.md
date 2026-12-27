# 166 — Save and reuse workflow templates

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

Epic [164 — Workflows](164-epic-workflows.md)

## Goal

Save an editable workflow as a reusable template. Start independent copies without carrying over any jobs or run state.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Workflow templates

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Templates](../mocks/pages/workflows-page/templates.html), [Edit a copy](../mocks/pages/workflows/template.html), [Delete](../mocks/pages/workflows-page/delete-template.html)
- [Cards](../design-system/components/card.html), [Forms](../design-system/patterns/forms.html)
- [Detailed design](../detailed-designs/workflows/workflow-templates/README.md)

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

Keep prompts, settings, layout and connectors. Saving a template must never start work. Depends on [165](165-visual-workflows.md).

The template row uses the standard danger button for a confirmed deletion. With no runs, the existing empty state follows the templates. The editor preserves a failed submission for retry. A template update requires the current revision.

Verified the built app on an isolated node with a test agent. Saving left both the queue and runs empty. A reloaded copy preserved its connections, ran three jobs and still opened after template deletion.

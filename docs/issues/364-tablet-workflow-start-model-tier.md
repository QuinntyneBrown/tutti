# 364 — Select model tier when starting a workflow in tablet mode

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 0.5 days

## Goal

Let the owner select or override a saved workflow's model tier with large touch targets in the start confirmation or parameter dialog on tablet mode before launching the run. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-301](../specs/L2.md#l2-301-workflows-in-tablet-mode) — Workflows in tablet mode
- [L2-313](../specs/L2.md#l2-313-select-a-model-tier-on-a-workflow-and-its-steps) — Select a model tier on a workflow and its steps

## Design

- [Magic Patterns · Tablet mode](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) (confirm Model tier tiles in tablet workflow start dialog before coding)
- [Tablet workflow start mocks](../mocks/pages/tablet/start-confirm.html)
- [Tablet mode](../detailed-designs/web-ui/tablet-mode/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed Tablet mode `tutti-segmented-control` `tiles` inside confirmation and parameter dialogs)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI — N/A: no new tokens or primitives required; reuses `segmented--tiles`)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [354](354-workflow-model-tier-planning.md).

### Implementation scope
- Update `TabletWorkflows` (`frontend/projects/tutti/src/app/tablet/tablet-workflows/tablet-workflows.{ts,html,scss}`):
  - When a saved workflow is tapped, initialize a `selectedTier` signal from `template.definition.modelTier ?? ''`.
  - In the **Start “<name>”?** confirmation dialog (and alongside/before parameter launch when the workflow has parameters), render a touch-friendly `tutti-segmented-control` (`tiles`) for **Model tier** (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`) with 64 px+ touch targets.
  - When confirming **Start**, send `definition: { ...template.definition, modelTier: selectedTier || undefined }` in `POST /api/workflows` so the chosen tier applies to the run without mutating the saved template.
- Confirm in Magic Patterns, update `docs/mocks/pages/tablet/start-confirm.html` and `start.html`, verify landscape/portrait touch layouts (including short landscape screens like 844 × 390 so dialog actions remain reachable), and add Angular unit tests + Playwright test.

### Out of scope for this slice
- Tablet new-job creation (see [363](363-tablet-new-job-model-tier.md)).
- Desktop workflow editor (see [361](361-workflow-editor-default-tier.md), [362](362-workflow-card-tier-override.md)).

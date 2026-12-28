# 362 — Override model tier per job card in the Workflow editor

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Let the user override the model tier on individual job or loop cards in the Workflow editor (defaulting to the workflow's tier) and show a subtle tier indicator on cards that override it. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-313](../specs/L2.md#l2-313-select-a-model-tier-on-a-workflow-and-its-steps) — Select a model tier on a workflow and its steps

## Design

- [Magic Patterns · Workflow editor](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB) (confirm card-level Model tier control and canvas badge before coding)
- [Workflow mocks](../mocks/pages/workflows/default.html)
- [Workflows page](../detailed-designs/web-ui/workflows-page/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed `tutti-form-field`/`tutti-select` in card details and token-based `.workflow-card__tier` badge)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI — `.workflow-card__tier` token rule added to `components.css`)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [361](361-workflow-editor-default-tier.md).

### Implementation scope
- Extend `WorkflowCard` in `frontend/projects/tutti/src/app/workflows/workflow.ts` with `modelTier?: ModelTier`.
- Update the card details panel in `WorkflowPage` (`frontend/projects/tutti/src/app/workflows/workflow-page/workflow-page.{ts,html,scss}`):
  - For job and loop cards (`!isPause && !isNested`), add a **Model tier** selector (`tutti-select`) with options:
    - `Inherit (<workflow tier label or Default>)` (`''` → sets `modelTier: undefined`)
    - `Frontier` (`frontier`)
    - `Deep Work` (`deep-work`)
    - `Balanced` (`balanced`)
    - `Fast` (`fast`)
  - Hide the control on `pause` and `workflow` cards; show it read-only when inspecting a `run()`.
- Update `WorkflowCanvas` (`frontend/projects/tutti/src/app/workflows/workflow-canvas/workflow-canvas.{ts,html,scss}`):
  - Display a compact tier tag (using design tokens / existing badge styling) on job/loop cards that set an explicit `card.modelTier` so authors can scan mixed-tier workflows (e.g., Frontier planner → Fast workers → Deep Work reviewer) at a glance.
- Confirm in Magic Patterns, update `docs/mocks/pages/workflows/` mocks, update `docs/design-system/` if needed, and add Angular unit tests + Playwright test verifying card override, inherit reset, pause/nested card exclusion, and canvas badge rendering.

### Out of scope for this slice
- Workflow-level default tier (see [361](361-workflow-editor-default-tier.md)).
- Tablet mode (see [363](363-tablet-new-job-model-tier.md), [364](364-tablet-workflow-start-model-tier.md)).

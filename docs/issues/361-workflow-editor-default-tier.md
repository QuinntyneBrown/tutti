# 361 — Select a workflow's default model tier in the Workflow editor

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

When creating or editing a workflow, let the user select a workflow-wide default model tier (**Default**, **Frontier**, **Deep Work**, **Balanced**, or **Fast**) in the Workflow editor, reflect it in readiness checks, saves, runs, schedules, downloads, and copies, and display it on workflow runs. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-108](../specs/L2.md#l2-108-check-workflow-readiness-before-dispatch) — Check workflow readiness before dispatch
- [L2-313](../specs/L2.md#l2-313-select-a-model-tier-on-a-workflow-and-its-steps) — Select a model tier on a workflow and its steps

## Design

- [Magic Patterns · Workflow editor](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB) (confirm workflow-level Model tier control before coding)
- [Workflow mocks](../mocks/pages/workflows/default.html)
- [Workflows page](../detailed-designs/web-ui/workflows-page/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed Workflow readiness bar select beside Required agent)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI — N/A: no new tokens or primitives required)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [354](354-workflow-model-tier-planning.md).

### Implementation scope
- Extend `WorkflowDefinition` in `frontend/projects/tutti/src/app/workflows/workflow.ts` with `modelTier?: ModelTier`.
- Update `WorkflowPage` (`frontend/projects/tutti/src/app/workflows/workflow-page/workflow-page.{ts,html,scss}`):
  - Add a `modelTier` signal (initialized from loaded template, uploaded draft, or copied run via **Use as draft**).
  - Add a **Model tier** selector next to **Required agent** in the workflow controls section (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`), disabled while `busy()`.
  - Include `modelTier` (when set; omit when `Default`) in the `WorkflowDefinition` built for `Run workflow`, `Schedule workflow`, `Run workflow with wizard`, `Save as template`, `Update template`, `Download workflow`, and `Check readiness`.
  - When viewing an existing run (`run()`), display the run's chosen `modelTier` as a concise read-only fact/pill when set.
- Confirm in Magic Patterns, update `docs/mocks/pages/workflows/` mocks, update `docs/design-system/` if needed, and add Angular unit tests + Playwright test covering selection, template load, **Use as draft**, readiness check, and run display.

### Out of scope for this slice
- Per-card tier overrides and canvas card badges (see [362](362-workflow-card-tier-override.md)).
- Tablet workflow launching (see [364](364-tablet-workflow-start-model-tier.md)).

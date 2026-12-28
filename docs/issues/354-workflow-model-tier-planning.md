# 354 — Support model tier on workflows, step cards and nested workflows

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Allow a workflow definition to specify a default `modelTier` and allow individual job or loop cards to override it, propagating the effective tier into planned job drafts, nested workflows, and workflow readiness previews. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-108](../specs/L2.md#l2-108-check-workflow-readiness-before-dispatch) — Check workflow readiness before dispatch
- [L2-261](../specs/L2.md#l2-261-nested-workflows) — Nested workflows
- [L2-313](../specs/L2.md#l2-313-select-a-model-tier-on-a-workflow-and-its-steps) — Select a model tier on a workflow and its steps

## Design

- [Run workflow](../detailed-designs/workflows/run-workflow/README.md)
- [Nested workflows](../detailed-designs/workflows/nested-workflows/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend workflow model, planning, and readiness preview only
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [351](351-job-draft-model-tier.md) and [352](352-model-tier-capabilities-and-eligibility.md).

### Precedence rules
1. Job/loop card `card.ModelTier` (highest precedence)
2. Embedded/child workflow `child.ModelTier`
3. Parent workflow `parent.ModelTier`
4. `null` (use the worker provider's default model)

### Implementation scope
- Extend `WorkflowDefinition` and `WorkflowCard` in `backend/src/Tutti.Node/Workflows/WorkflowDefinition.cs`:
  - Add `[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelTier = null` to both `WorkflowDefinition` and `WorkflowCard`.
- Validate in `WorkflowDefinition.Plan(int depth, ref int total)`:
  - Reject any non-null `ModelTier` on `WorkflowDefinition` or `WorkflowCard` that is not one of `frontier`, `deep-work`, `balanced`, `fast` with a clear `WorkflowException`.
  - Reject `card.ModelTier != null` on `pause` cards (pauses do not run agents) and on `workflow` cards unless defined via the embedded workflow (or explicitly support `card.ModelTier` overriding the nested workflow's inherited default — decide one clear rule in L2-313 and enforce it consistently).
  - For job/loop cards, set `ModelTier = card.ModelTier ?? ModelTier` on the planned `JobDraft`.
- Update `WorkflowDefinition.Effective(...)` (`WorkflowDefinition.cs`) and its call sites in `WorkflowProgress.cs` (`Advance`) and `FactoryDiagnostics.cs` (`Preview`):
  - Propagate `parentModelTier` so a nested workflow uses `ModelTier ?? parentModelTier` (preserving any explicit child workflow or child card override while inheriting the parent's tier when unset).
- Verify `FactoryDiagnostics.Preview` (`backend/src/Tutti.Node/Api/FactoryDiagnostics.cs`) evaluates `Eligibility.Missing(item.Draft, c.Capabilities)` with the resolved `ModelTier` on every flattened step so the readiness matrix shows which computers can run each step's tier.
- Add acceptance tests covering workflow-level tier, per-card override, nested workflow inheritance & override, invalid tier 400 error, pause card rejection, and readiness preview output.

### Out of scope for this slice
- Templates, upload/download files, schedules, generated task lists, and recovery (see [355](355-workflow-model-tier-persistence.md)).
- Workflow editor UI (see [361](361-workflow-editor-default-tier.md) and [362](362-workflow-card-tier-override.md)).

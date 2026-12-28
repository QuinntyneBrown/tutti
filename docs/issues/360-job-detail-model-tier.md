# 360 — Show model tier and resolved model on the Job detail page

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 0.5 days

## Goal

Show the requested model tier (e.g., **Deep Work**) and the concrete provider and model that executed the job (e.g., `claude · Opus`) on the Job detail page so the owner can verify which tier and model ran. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer
- [L2-272](../specs/L2.md#l2-272-what-the-agent-reports-while-it-works) — What the agent reports while it works
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [Magic Patterns · Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) (confirm Model tier / Model fact rows before coding)
- [Job detail mocks](../mocks/pages/job/default.html)
- [Description list](../design-system/components/description-list.html)
- [Job detail](../detailed-designs/web-ui/job-detail/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed Job Detail `tutti-description-list` and `tutti-fact` primitives)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI — N/A: no new tokens or primitives required; reuses `tutti-fact`)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [351](351-job-draft-model-tier.md) and [353](353-worker-resolve-model-tier.md).

### Implementation scope
- Extend frontend job detail types in `frontend/projects/tutti/src/app/core/job-detail-store.ts` (and `job-view.ts` if needed) to include `draft.modelTier?: ModelTier` and `run.model?: string`.
- Update `JobDetail` (`frontend/projects/tutti/src/app/jobs/job-detail/job-detail.{ts,html,scss}`):
  - When `j.draft.modelTier` is set, display a `Model tier` fact in the Job description list using the human-readable tier label (`Frontier`, `Deep Work`, `Balanced`, `Fast`), reusing `tutti-fact`.
  - When `j.run?.model` is reported, show the concrete model alongside the agent name (e.g., `claude · Opus` or a `Model` fact, per Magic Patterns confirmation) while omitting the row cleanly for older jobs that have neither field.
  - Ensure waiting messages for missing model tiers render cleanly without raw capability prefixes.
- Confirm in Magic Patterns, update `docs/mocks/pages/job/` mocks (`default` / `succeeded` / `unrunnable`), update `docs/design-system/` if any pattern changes, and add Angular unit tests + Playwright test covering jobs with a tier, with a resolved model, and legacy jobs with neither.

### Out of scope for this slice
- Job creation dialog (see [359](359-new-job-dialog-model-tier.md)).
- Workflow editor UI (see [361](361-workflow-editor-default-tier.md), [362](362-workflow-card-tier-override.md)).

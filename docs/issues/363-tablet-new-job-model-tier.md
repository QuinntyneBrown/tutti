# 363 — Select model tier in tablet New job

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 0.5 days

## Goal

Let the owner pick the model tier with large touch tiles when creating a job in tablet mode, and preserve the tier when copying a previous job with **Do again**. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-300](../specs/L2.md#l2-300-new-job-in-tablet-mode) — New job in tablet mode
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [Magic Patterns · Tablet mode](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) (confirm Model tier tiles on tablet New job before coding)
- [Tablet New job mock](../mocks/pages/tablet/new-job.html)
- [Tablet mode](../detailed-designs/web-ui/tablet-mode/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed Tablet mode `tutti-segmented-control` `tiles` primitive)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI — N/A: no new tokens or primitives required; reuses `segmented--tiles`)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [351](351-job-draft-model-tier.md) and [352](352-model-tier-capabilities-and-eligibility.md).

### Implementation scope
- Extend `TabletDraft` (`frontend/projects/tutti/src/app/tablet/tablet-draft.ts`) with a `modelTier` signal (`ModelTier | ''`, default `''`).
- Update `TabletNewJob` (`frontend/projects/tutti/src/app/tablet/tablet-new-job/tablet-new-job.{ts,html,scss}`):
  - Add a **Model tier** section reusing `tutti-segmented-control` with `tiles` (same 64 px+ touch-target pattern as the existing **Repository** selector) offering `Default`, `Frontier`, `Deep Work`, `Balanced`, and `Fast`.
  - Include `modelTier` in `POST /api/jobs` when a tier is selected (omit for `Default`) and reset after successful submission.
  - When tapping a **Do again** card, copy that job's `draft.modelTier` (if set) into the draft as well as its prompt and repository.
- Confirm in Magic Patterns, update `docs/mocks/pages/tablet/new-job.html` (and related tablet new-job error/invalid states if needed), check landscape & portrait touch layouts (360, 768, 1280 px, light and dark), and add Angular unit tests + Playwright test.

### Out of scope for this slice
- Starting workflows in tablet mode (see [364](364-tablet-workflow-start-model-tier.md)).

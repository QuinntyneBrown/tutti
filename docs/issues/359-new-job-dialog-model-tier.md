# 359 — Select model tier in the New job dialog

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 0.5 days

## Goal

When creating a job (or follow-up job) in the New job dialog, let the user select the model tier (**Default**, **Frontier**, **Deep Work**, **Balanced**, or **Fast**) directly in the dialog, with an immediate warning if no eligible computer supports that tier. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog
- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [Magic Patterns · Factory, New job dialog](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) (confirm Model tier control placement before coding)
- [New job mocks](../mocks/dialogs/new-job/default.html)
- [New job dialog](../detailed-designs/web-ui/new-job-dialog/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses confirmed `NewJobDialog` `tutti-form-field` and `tutti-segmented-control` primitives)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI — N/A: no new tokens or primitives required; reuses `tutti-form-field` and `tutti-segmented-control`)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [351](351-job-draft-model-tier.md) and [352](352-model-tier-capabilities-and-eligibility.md).

### Implementation scope
- Use (or create if not yet added) shared `frontend/projects/tutti/src/app/core/model-tiers.ts` for the 4 tier definitions (`frontier`, `deep-work`, `balanced`, `fast`).
- Extend `JobDraftValue` in `frontend/projects/tutti/src/app/core/job-draft-store.ts` with `modelTier: ModelTier | ''` (default `''` = provider default), persisted while the dialog is closed/reopened and cleared on `reset()`.
- Update `NewJobDialog` (`frontend/projects/tutti/src/app/jobs/new-job-dialog/new-job-dialog.{ts,html,scss}`):
  - Place a **Model tier** control (reusing `tutti-segmented-control` or `tutti-select` per Magic Patterns confirmation) directly visible in the dialog — NOT hidden behind **More options** — with options `Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`.
  - Include `modelTier` in the `POST /api/jobs` and `POST /api/schedules` request bodies only when a tier is selected (omit when `Default`).
  - Map `modelTier` server errors in `fieldOf(key)` to display inline on the field.
  - Extend the existing `capabilityWarning` computation to also check `tier:<selected>` (or `agent:<name>:tier:<selected>` if an `agent:` capability is typed) against online computers (respecting `localOnly`) so the user sees an immediate warning when no eligible computer can run that tier.
  - When opening **Create follow-up**, pre-select the source job's `modelTier` if present (editable before submit).
- Update `docs/mocks/dialogs/new-job/` mocks (`default`, `invalid`, `busy`), design system forms pattern if updated, and add Angular unit tests + Playwright test.

### Out of scope for this slice
- Job detail display (see [360](360-job-detail-model-tier.md)).
- Tablet new-job view (see [363](363-tablet-new-job-model-tier.md)).

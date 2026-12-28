# 351 — Accept and store model tier on job drafts

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 0.5 days

## Goal

Allow callers of `POST /api/jobs` (owner UI and client tokens) and standalone job schedules to pass an optional `modelTier`, validate it, record it on `JobDraft` in the ledger, preserve it on retries, and include it in job deduplication. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job
- [L2-021](../specs/L2.md#l2-021-deduplicate-active-jobs) — Deduplicate active jobs
- [L2-062](../specs/L2.md#l2-062-clients-submit-jobs-and-see-only-their-own) — Clients submit jobs and see only their own
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [Submit job](../detailed-designs/jobs/submit-job/README.md)
- [Deduplication](../detailed-designs/jobs/deduplication/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend job draft contract, ledger event, and API validation only
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [349](349-model-tier-provider-defaults.md).

### Implementation scope
- Extend `JobDraft` (`backend/src/Tutti.Node/Jobs/JobDraft.cs`):
  - Add `public string? ModelTier { get; init; }` (or typed property serialized as lowercase slug) decorated with `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` so ordinary drafts without a tier remain byte-compatible with older peers in a mixed-version factory.
- Update `JobDraftParser` (`backend/src/Tutti.Node/Jobs/JobDraftParser.cs`):
  - Add `"modelTier"` to `Known`.
  - When present and non-null, require one of the four lowercase tier slugs (`frontier`, `deep-work`, `balanced`, `fast`); otherwise add a field error under `"modelTier"`.
  - Ensure `JobDraftParser.Validate(JobDraft)` (used for peer-replicated drafts) validates `ModelTier` cleanly as well.
- Update `DedupIdentity.Of` (`backend/src/Tutti.Node/Jobs/DedupIdentity.cs`):
  - When `draft.ModelTier` is non-null (and no explicit `DedupKey` is set), include `("tier", draft.ModelTier)` in the identity parts so submitting the same prompt at `frontier` and `fast` creates two distinct jobs instead of deduplicating them.
  - When `draft.ModelTier` is `null`, keep the hash inputs 100% identical to today for backward compatibility.
- Verify `POST /api/jobs/{id}/retry` (`JobEndpoints.cs`) and `ScheduleRequest.Draft()` (`ScheduleRequest.cs`) automatically carry `ModelTier` through `JobDraft` and add acceptance tests confirming both.
- Verify `GET /api/jobs/{id}` returns `draft.modelTier` when set and omits it when null.

### Out of scope for this slice
- Capability matching / waiting messages (see [352](352-model-tier-capabilities-and-eligibility.md)).
- Worker agent resolution / CLI `--model` passing (see [353](353-worker-resolve-model-tier.md)).
- Frontend dialogs and CLI options (see [356](356-cli-submit-model-tier.md), [359](359-new-job-dialog-model-tier.md)).

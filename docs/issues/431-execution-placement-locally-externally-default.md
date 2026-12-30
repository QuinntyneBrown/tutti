# 431 — Run jobs and workflows locally, externally, or by default

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

## Goal

Let the owner choose where a job or workflow runs using three options: **Default** (any eligible machine in the factory), **Locally** (this machine only, never shared with the factory mesh), and **Externally** (any eligible machine in the factory except this machine).

## Requirements

- [L2-260](../specs/L2.md#l2-260-this-computer-only) — This computer only
- [L2-264](../specs/L2.md#l2-264-failed-time-window-and-computer-groups) — Failed time window and computer groups
- [L2-346](../specs/L2.md#l2-346-run-jobs-and-workflows-locally-externally-or-by-default) — Run jobs and workflows locally, externally, or by default

## Design

- Magic Patterns: reuses existing `Segmented` (`tutti-segmented-control`) and `FormField` components alongside [This computer only](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=rAoaYWJeYD53e6PDkd1mEi)
- [Execution placement mocks](../mocks/dialogs/local-only/default.html) and [form pattern](../design-system/patterns/forms.html#local-only)
- [Detailed design](../detailed-designs/jobs/local-only/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI — reuses existing `Segmented` and `FormField` components)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

API and JSON files keep `localOnly?: boolean` and add a mutually exclusive optional `externalOnly?: boolean`, both omitted when `false` to preserve byte-compatibility with peers. Setting both to `true` returns `400 Bad Request`. The submitting computer is identified via `JobState.CreatedBy` (`JobCreated.Origin`), keeping templates, schedules, and exports portable without hardcoding node UUIDs.

Tablet mode stays minimal without the placement selector. Create follow-up pre-fills **Run on** to `Externally` (editable) when following up an external job and keeps follow-ups to `Locally` jobs locked to `Locally`. Nested workflows reject conflicting `LocalOnly` vs `ExternalOnly` parent/child scopes.

Verified:
- Initial red run of `ExternalOnlyTests` failed on missing `JobDraft.ExternalOnly`.
- Final backend targeted run (`ExternalOnly`, `Local_only`, `WorkflowChaining`, `WorkflowNested`, `FailedWindow`): 25/25 passed.
- Angular unit tests: `tutti` 460/460 passed, `components` 456/456 passed.
- Playwright `local-only.spec.ts`: 5/5 passed (320 px & 1280 px).
- `npm test`: 371 of 371 baseline cases passed (exit 0).

# 060 — Dependency results downstream and the dependency picker

**Status:** Completed · **Type:** Slice · **Journey:** J12 · **Effort:** 2.5 days

Epic: [058 — Pipelines](058-epic-pipelines.md)

## Goal

A stage's preamble includes each dependency's ID, title, summary and branch, and the New job dialog lets the user pick dependencies with a searchable job picker.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-032](../specs/L2.md#l2-032-job-dependencies) — Job dependencies (AC5)
- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog (dependency picker)

## Design

- Detailed design: [`docs/detailed-designs/pipelines/dependency-context/README.md`](../detailed-designs/pipelines/dependency-context/README.md)
- Mocks: `docs/mocks/dialogs/new-job`
- Mocks: `docs/mocks/dialogs/job-detail`

## Depends on

- [059 — Job dependencies](059-job-dependencies.md)
- [025 — New job dialog](025-new-job-dialog.md)

## Scope

- Preamble extension.
- Searchable job picker; dependencies and dependents in the detail drawer (already shown since 026 as Runs after and Waiting on it).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-032 AC5; picker component test.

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

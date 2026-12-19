# 060 — Dependency results downstream and the dependency picker

**Status:** Open · **Type:** Slice · **Journey:** J12 · **Effort:** 2.5 days

Epic: [058 — Pipelines](058-epic-pipelines.md)

## Goal

A stage's preamble includes each dependency's ID, title, summary and branch, and the New job dialog lets the user pick dependencies with a searchable job picker.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-029 — Job dependencies (AC5)
- L2-034 — New job dialog (dependency picker)

## Design

- Detailed design to write: `docs/detailed-designs/pipelines/dependency-context/README.md`
- Mocks: `docs/mocks/dialogs/new-job`
- Mocks: `docs/mocks/dialogs/job-detail`

## Depends on

- [059 — Job dependencies](059-job-dependencies.md)
- [025 — New job dialog](025-new-job-dialog.md)

## Scope

- Preamble extension.
- Searchable job picker; dependencies and dependents in the detail drawer.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-029 AC5; picker component test.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

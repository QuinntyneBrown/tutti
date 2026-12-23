# 268 — Share the create-tutti-jobs skill

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 0.5 day

## Goal

Make the same job creation skill available in both project skill directories. A single request can describe one job or a workflow with independent and dependent jobs.

## Requirements

- [L2-079](../specs/L2.md#l2-079-tutti-submit-and-tutti-jobs) — Submit jobs and reuse submission keys
- [L2-080](../specs/L2.md#l2-080-tutti-wait) — Check prerequisites
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Prefer a native workflow for multiple jobs

## Design

- [The tutti command](../detailed-designs/cli/tutti-command/README.md)
- [Build and run a workflow](../detailed-designs/workflows/run-workflow/README.md)

## Definition of done

- [x] 1. Update L1-024 and L2-079
- [x] 2. Update J22
- [x] 3. Magic Patterns — N/A, no screen changes
- [x] 4. HTML mocks — N/A, no markup changes
- [x] 5. Design system — N/A, no component changes
- [x] 6. Describe the workflow helper and its use of the CLI
- [x] 7. Check both skill copies, simulate job submission and run `npm test`
- [x] 8. Update the requirement, journey and issue status and push to `main`

## Notes

Keep the contents of `create-tutti-jobs.zip` from job `1515cdca-8b10-4ca6-a2d1-f6b7d0974d4d` together in each directory. Preview and simulated tests require no live jobs.

`node --test tests/create-tutti-jobs.test.mjs` failed on the missing skill and passed after import. Both copies passed validation and the original job's 11 simulated tests, including dependency failures and interrupted submissions. All 371 pre-push checks passed.

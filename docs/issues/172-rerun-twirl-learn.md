# 172 — Rerun Software Development for Twirl & Learn

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Complete the Twirl & Learn run using bozza and verify the actual game, repository and tests.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Launch a copy
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Generate implementation jobs

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

- [x] 1. Requirements — N/A, existing workflow
- [x] 2. Journeys — N/A, J24 unchanged
- [x] 3. Magic Patterns — N/A, no Tutti UI change
- [x] 4. HTML mocks — N/A, no Tutti UI change
- [x] 5. Design system — N/A, no Tutti UI change
- [x] 6. Detailed design — N/A, local workflow operation
- [ ] 7. Verify run, generated tasks, repository, build and tests
- [ ] 8. Record results and push

## Notes

Keep the Git checkout in ~/projects/twirl_learn. Preserve the existing local game and Magic Patterns project. Integrate isolated job artifacts in the project checkout. Track game changes separately there.

# 173 — Report incomplete workflow jobs as failures

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Show the agent's blocker and stop dependent work even when the agent process exits successfully.

## Requirements

- [L2-090 AC7](../specs/L2.md#l2-090-visual-workflows)

## Design

- [Workflow outcomes](../detailed-designs/workflows/run-workflow/README.md)

## Definition of done

- [x] 1. Update L1 and L2
- [x] 2. Update J24
- [x] 3–5. N/A for Magic Patterns, mocks and design system. Worker-only correction uses existing failure and cancellation states.
- [x] 6. Design the outcome check
- [x] 7. Red then green acceptance tests and npm test
- [x] 8. Update statuses and push main

## Notes

A previous repository job reported blocked creation and exited zero. Do not infer completion from arbitrary prose.
All five regression cases failed before the change. The generator exposed a second failure in run status priority. All 35 workflow cases passed after the fix. npm test passed including 636 acceptance tests and 149 browser tests. The default run skips 12 integration tests.

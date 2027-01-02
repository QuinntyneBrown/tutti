# 549 — Recognise a gap that repeats

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

A job that has done all it can ends with a clear account of what somebody else must do, instead of repeating the same repair until the agent's usage limit is reached.

## Requirements

- [L2-356](../specs/L2.md#l2-356-recognise-a-gap-that-repeats) — Recognise a gap that repeats

## Design

- [A gap that repeats](../detailed-designs/workflows/evaluation/README.md#a-gap-that-repeats)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-032 already covers it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (worker only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (worker only) — HTML mocks match the design (UI)
- [x] 5. N/A (worker only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Found in the ledger of a live factory. On 2026-12-31, jobs 04ae047c and c1e55c6f went through 28 and 25 evaluations in about 8 and 7 hours. What was left needed the maintainer of another project to approve a fix, which neither job could do. Every evaluation asked for it again. Then the agent reached its weekly usage limit, and a third job that needs the same agent has waited since.

The evaluator could already descope work that is impossible, but it wasn't told that it was repeating itself.

The tests use scripted evaluators. They show that the count reaches the evaluator and the agent and that a descope then ends the job. How a real model decides with it was not tested.

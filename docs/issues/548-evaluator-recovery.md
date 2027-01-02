# 548 — Recover from an evaluator that hangs or fails

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

A job whose work is finished never waits forever for its evaluator, and never repeats the work because the evaluator had a problem.

## Requirements

- [L2-355](../specs/L2.md#l2-355-recover-from-an-evaluator-that-hangs-or-fails) — Recover from an evaluator that hangs or fails

## Design

- [When the evaluator fails](../detailed-designs/workflows/evaluation/README.md#when-the-evaluator-fails)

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

Found by reading the worker, not from a failure on a live computer. None of the 87 evaluation retries in this computer's ledger came from an evaluator problem. A hang would not appear there: the heartbeat goes on, so the lease never ends and nothing is recorded.

Before this, only the agent's own run was watched for a stall. A usage limit during the evaluation counted as failed work, and a single crash or unreadable decision repeated the whole attempt.

Eight of the nine new test cases failed first. The ninth, cancelling during an evaluation, passed before and guards what already worked. `EvaluationTests.Missing_evidence_then_gap_then_descope_releases_the_next_step` now expects one attempt fewer, because an empty decision is asked for again.

An evaluator whose agent doesn't report events (Antigravity, Copilot or custom arguments) can still hang, unless the agent has a timeout.

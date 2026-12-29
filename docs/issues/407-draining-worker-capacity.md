# 407 — Exclude draining workers from queue availability

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

## Goal

Explain when an update prevents a queued job from starting and show when another computer can actually take it.

## Requirements

- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job
- [L2-101](../specs/L2.md#l2-101-explain-why-a-computer-cannot-take-work) — Explain why a computer cannot take work
- [L2-279](../specs/L2.md#l2-279-updates-wait-for-running-jobs) — Updates wait for running jobs

## Design

- [Detailed design](../detailed-designs/scheduling/eligibility/README.md)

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

## Notes

At 22:49:55 UTC on 2026-12-29 the Mac was waiting to install 0.1.315 with one running job and four configured slots. UnrunnableJobs.Computers counts three local openings while JobWorker.FillSlots refuses new claims during a hold. The audit in [406](406-ready-job-claim.md) had no waiting explanation. Peers also advertised free slots, so this discrepancy alone does not explain the full wait.

1. Use effective claim capacity in the queue diagnostics, accounting for update holds and slots reserved by pending claims. Preserve the owner’s configured acceptance preference.
2. During a drain, test a local-only job and a factory job without an eligible peer. Show the update reason consistently on the board and in job detail, with the running job that delays restart.
3. With an eligible peer, keep the local exclusion in computer diagnostics without saying the entire factory is blocked. Clear it automatically when the hold ends. Verify the transition without refreshing the page.

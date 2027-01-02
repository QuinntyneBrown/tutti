# 546 — Stop leftover processes and leave locked folders behind

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Nothing that an attempt started keeps running after it. If the job's folder is still locked, the next attempt works in a fresh copy instead of failing.

## Requirements

- [L2-353](../specs/L2.md#l2-353-stop-leftovers-and-leave-locked-folders-behind) — Stop leftovers and leave locked folders behind
- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace (AC6)
- [L2-274](../specs/L2.md#l2-274-go-on-from-the-last-attempt) — Go on from the last attempt (AC4)

## Design

- [Leftover processes and locked folders](../detailed-designs/agents/job-workspace/README.md#leftover-processes-and-locked-folders)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A (worker only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (worker only) — HTML mocks match the design (UI)
- [x] 5. N/A (worker only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The owner asked: "kill each attempt's leftover processes, and if the folder's still locked, retry in a fresh copy."

Before this, Tutti stopped the process tree only on a timeout, cancel or stall. After a normal exit, a development server or build server lived on. On Windows it kept the folder locked, the folder couldn't be set aside, and the job failed with "Unexpected error".

A fresh copy is a new checkout, not a copy of the locked files. The locked folder stays as it is until normal clean-up.

In a real case, job a4d6811a on M5 failed on every retry that was checked. An orphaned Git Bash process worked in its `scratch` folder, and Windows refused to move the checkout.

All ten new tests that apply on Windows failed first, then passed. Twelve older acceptance tests in the related classes (`KeptCheckoutTests`, `CheckoutFailureCauseTests`, `ReviewOnlyJobTests` and others) fail with and without this change.

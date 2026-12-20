# 121 — tutti cancel

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 0.5 day

Epic: [118 — The tutti command](118-epic-tutti-command.md)

## Goal

`tutti cancel <id>` cancels a job the client sent, and says plainly when it cannot.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-081](../specs/L2.md#l2-081-tutti-cancel) — tutti cancel (AC1-AC3)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/cli/tutti-command/README.md` (cancel)

## Depends on

- [119 — tutti submit and tutti jobs](119-tutti-submit-and-jobs.md)
- [104 — Clients cancel their own jobs](104-clients-cancel-own-jobs.md)

## Scope

- `tutti cancel <id>` with `--wait`; the messages and exit codes of L2-081.

## Out of scope

- Cancelling several jobs at once.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-081 AC1**: Given a running job the client sent, when `tutti cancel <id> --wait` runs, then it exits 0 once the job is `Cancelled`.
- **L2-081 AC2**: Given a finished job, when `tutti cancel <id>` runs, then it prints "The job has already finished" and exits 4.
- **L2-081 AC3**: Given a job that another client sent, when `tutti cancel <id>` runs, then it prints "No job <id> for this token" and exits 4.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-081 Implemented
- [x] 2. Journeys updated at start — J22 (now 63%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: terminal command, with no screens; its messages are specified in L2-081
- [x] 4. HTML mocks match the design (UI) — N/A: terminal command, with no screens; its messages are specified in L2-081
- [x] 5. Design system updated (UI) — N/A: terminal command, with no screens; its messages are specified in L2-081
- [x] 6. Detailed design written — [cli/tutti-command](../detailed-designs/cli/tutti-command/README.md), cancel
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `TuttiCancelTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Completed on 2026-12-20.

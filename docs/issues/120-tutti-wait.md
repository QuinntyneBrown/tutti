# 120 — tutti wait prints the job's output

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 1.5 days

Epic: [118 — The tutti command](118-epic-tutti-command.md)

## Goal

`tutti wait <id>`, or `tutti submit --wait`, waits for the job and prints its output, with an exit code that scripts can use.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-080](../specs/L2.md#l2-080-tutti-wait) — tutti wait (AC1-AC6)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/cli/tutti-command/README.md` (wait)

## Depends on

- [119 — tutti submit and tutti jobs](119-tutti-submit-and-jobs.md)

## Scope

- Polling `GET /api/jobs/{id}` with backoff from 1 s to 5 s (the stream comes with [123](123-tutti-follow.md)).
- Status lines on standard error; `--pretty`, `--quiet` and `--timeout`; the exit codes of L2-080.

## Out of scope

- Live output: [123](123-tutti-follow.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-080 AC1**: Given a job that succeeds with the JSON output `{"total": 3}`, when `tutti wait <id>` runs, then standard output is exactly `{"total":3}` and the exit code is 0.
- **L2-080 AC2**: Given a job that fails its schema, when `tutti wait <id>` runs, then standard error shows the summary and each error as `<path>: <message>`, and the exit code is 1.
- **L2-080 AC3**: Given `tutti submit --wait "x"`, when the job ends, then it prints the output and exits as `tutti wait` does.
- **L2-080 AC4**: Given `--timeout 30s` and a job that runs for 2 minutes, when 30 s pass, then `tutti wait` exits 7, and the job is still `Running`.
- **L2-080 AC5**: Given the network drops for 20 s while it waits, when the network returns, then `tutti wait` still prints the output and exits 0.
- **L2-080 AC6**: Given the job is cancelled, then `tutti wait` prints "The job was cancelled by <who>" and exits 6.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-080 Implemented; `GET /api/jobs/{id}` gains `nodeName`
- [x] 2. Journeys updated at start — J22 (now 56%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: terminal command, with no screens; its messages are specified in L2-080
- [x] 4. HTML mocks match the design (UI) — N/A: terminal command, with no screens; its messages are specified in L2-080
- [x] 5. Design system updated (UI) — N/A: terminal command, with no screens; its messages are specified in L2-080
- [x] 6. Detailed design written — [cli/tutti-command](../detailed-designs/cli/tutti-command/README.md), wait
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `TuttiWaitTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Completed on 2026-12-20. "Running on <computer>" needed the computer's name, which a client token can't read from the peers, so `GET /api/jobs/{id}` now carries `nodeName`. The tests use a 1 s `--timeout` for AC4 and a 1.5 s outage for AC5; the behaviour does not depend on the length.

# 123 — tutti follow

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 2 days

Epic: [118 — The tutti command](118-epic-tutti-command.md)

## Goal

`tutti follow <id>`, or `tutti submit --follow`, shows a job's output live and its result at the end, and picks up where it left off after a dropped connection.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-083](../specs/L2.md#l2-083-tutti-follow) — tutti follow (AC1-AC6)
- [L2-060](../specs/L2.md#l2-060-sign-in-with-a-client-token) — Sign in with a client token: `GET /api/jobs/{id}/output` joins the client routes, for the client's own jobs
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail: the output stream of AC1 also answers a client's token, and the UI session as before

## Design

- Detailed design, written at step 6: `docs/detailed-designs/cli/tutti-command/README.md` (follow)

## Depends on

- [120 — tutti wait prints the job's output](120-tutti-wait.md)
- [026 — Job detail drawer](026-job-detail-drawer.md)
- [063 — Stream output from remote computers](063-remote-output-stream.md)

## Scope

- `GET /api/jobs/{id}/output` on the client allowlist: a client token instead of the UI session, for the client's own jobs (`404` otherwise).
- A Server-Sent Events client for that stream, which reconnects after a drop and skips the lines of the opening snapshot that it already printed.
- Status changes from `GET /api/jobs/{id}`, polled as `tutti wait` does.
- Live lines and status changes on standard error, the output on standard output at the end; Ctrl+C stops following without cancelling.

## Out of scope

- Following several jobs at once.
- Following through the job event stream of [108](108-job-event-stream.md) to [110](110-resume-dropped-stream.md): it serves web apps, and using it would make [118](118-epic-tutti-command.md) wait for [107](107-epic-live-updates.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-083 AC1**: Given a running job whose agent prints 3 lines, when `tutti follow <id>` runs, then the 3 lines appear on standard error as they are printed, and when the job succeeds its output is printed on standard output and the exit code is 0.
- **L2-083 AC2**: Given the connection drops after line 10 of 50, when it returns, then lines 11 to 50 each appear exactly once.
- **L2-083 AC3**: Given the user presses Ctrl+C, then `tutti follow` prints the "Stopped following" line and exits 130, and the job is still running.
- **L2-083 AC4**: Given `tutti submit --follow "x"`, when it runs, then it follows the new job the same way.
- **L2-083 AC5**: Given a job running on a peer, when `tutti follow <id>` runs against the computer that holds the client's token, then each line appears as the peer's agent prints it.
- **L2-083 AC6**: Given a job that another client sent, when `GET /api/jobs/{id}/output` is called with this client's token, then the response is `404`; given the UI session, the route answers as before.
- Regression: L2-038 AC1, the job's page still streams output with the UI session.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-083 Implemented
- [x] 2. Journeys updated at start — J22 (now 100%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: terminal command, with no screens; its messages are specified in L2-083
- [x] 4. HTML mocks match the design (UI) — N/A: terminal command, with no screens; its messages are specified in L2-083
- [x] 5. Design system updated (UI) — N/A: terminal command, with no screens; its messages are specified in L2-083
- [x] 6. Detailed design written — [cli/tutti-command](../detailed-designs/cli/tutti-command/README.md), follow
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `TuttiFollowTests`, `RemoteOutputTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- It reads the stream the job's page already uses, which relays lines from the peer that runs the job and starts each connection with every line so far. So the slice builds only on finished epics, and [118](118-epic-tutti-command.md) runs in parallel with [107](107-epic-live-updates.md).
- Completed on 2026-12-20. AC5 is checked on the route, with a client token on the computer that holds it while a peer runs the job; the `tutti` side of following is the same whichever computer runs the job.

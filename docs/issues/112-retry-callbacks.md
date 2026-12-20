# 112 — Retry callbacks until the client answers

**Status:** Open · **Type:** Slice · **Journey:** J20 · **Effort:** 2.5 days

Epic: [107 — Live updates for clients](107-epic-live-updates.md)

## Goal

A callback that does not get through is tried again on a schedule, even across a node restart, until the client answers or the tries run out. The owner sees it retrying or failed, and can send it again.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-074](../specs/L2.md#l2-074-callback-retries) — Callback retries (AC1-AC7)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/callbacks/README.md` (retries)
- Magic Patterns: the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen, jobs `callback-retrying` and `callback-failed` (with states `busy` and `saved` for **Send callback again**), and the row's "callback retrying" and "callback failed" in the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen.

## Depends on

- [111 — Signed callbacks when a job finishes, fails or is cancelled](111-signed-callbacks.md)

## Scope

- The schedule (5 tries: at once, then after 30 s, 1 min, 2 min and 4 min, as the design's attempt times show) on `TimeProvider`, kept in the node database.
- A `410` answer stops the tries; the last failure is logged with the job's ID.
- `POST /api/jobs/{id}/callback/retry`, an owner route on the computer that took the job, for one more try.
- The job's page: **Retrying** with the next attempt, **Failed** with **Send callback again**, and "Callback sent." after it works; the row's follow-up note.

## Out of scope

- Sending a callback again from a computer other than the one that took the job: only it holds the secret.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-074 AC1**: Given the receiver is down when the job ends and comes up 1 minute later, when the next try is due, then the receiver gets the callback with the same `Tutti-Delivery` id as the failed tries, and `callback.state` becomes `sent`.
- **L2-074 AC2**: Given the receiver answers `500` every time, when 5 tries have failed, then no more are sent, `callback.state` is `failed` with the last error "500 Internal Server Error", the log has a warning with the job's ID, the Callback section reads "Callback failed. Tutti tried 5 times and stopped, …", and the Jobs row reads "callback failed".
- **L2-074 AC3**: Given the receiver answers `410`, then no further try is sent.
- **L2-074 AC4**: Given a callback is pending when the node restarts, when the node is back, then the next try is sent at its planned time.
- **L2-074 AC5**: Given two tries of the same callback, when their signatures are checked, then each verifies with its own `t`.
- **L2-074 AC6**: Given a callback that is waiting for its third try, when the job's page is open, then it reads **Retrying** and "<client> hasn't confirmed yet. Attempt 3 of 5 in <time>.", and the Jobs row reads "callback retrying".
- **L2-074 AC7**: Given a failed callback and a receiver that now answers `200`, when the owner selects **Send callback again**, then the button reads "Sending…", then the section reads "Callback sent. <client> confirmed it at <time>." and lists the new attempt; given the request carries a client token, then the route answers `403`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — designed in [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) and [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK); confirm it against the acceptance tests
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.

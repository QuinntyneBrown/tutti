# 104 — Clients cancel their own jobs

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 1 day

Epic: [100 — Client jobs API](100-epic-client-jobs-api.md)

## Goal

A client cancels a job it sent. It cannot touch anyone else's job, and the Jobs page says which client cancelled it.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-067](../specs/L2.md#l2-067-clients-cancel-their-own-jobs) — Clients cancel their own jobs (AC1-AC4)
- [L2-027](../specs/L2.md#l2-027-cancel-and-retry) — Cancel and retry: a client can cancel its own jobs

## Design

- Detailed design, written at step 6: update to `docs/detailed-designs/lifecycle/cancel/README.md`
- Magic Patterns: the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen's job rows, whose status note reads "Cancelled by <name>"; a client name takes the same place.

## Depends on

- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)
- [054 — Cancel jobs across the factory](054-cancel-jobs.md)

## Scope

- `POST /api/jobs/{id}/cancel` on the client allowlist, for the client's own jobs only (`404` otherwise).
- `JobCancelRequested` records the client as the one who cancelled; the status note reads "Cancelled by <client name>".

## Out of scope

- Retry for clients: it stays an owner route (L2-062).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-067 AC1**: Given "Invoice bot" sent a job that is `Running` on a peer, when it posts `/api/jobs/{id}/cancel` with its token, then the response is `202`, and within 7 s the job is `Cancelled` on every computer, and no agent process from it remains.
- **L2-067 AC2**: Given a job sent by another client or from the UI, when "Invoice bot" cancels it, then the response is `404`, and the job does not change.
- **L2-067 AC3**: Given its own `Succeeded` job, when "Invoice bot" cancels it, then the response is `409`.
- **L2-067 AC4**: Given "Invoice bot" cancelled a job, when the Jobs page shows it, then its status note reads "Cancelled by Invoice bot".

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-067 Implemented; L2-027 unchanged (a client's cancel has its results)
- [x] 2. Journeys updated at start — J19 stays 19 days; 74% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — the Factory row's status note "Cancelled by Ada" takes a client's name in the same place (AC4)
- [x] 4. HTML mocks match the design (UI) — new `pages/job/cancelled` (Invoice bot cancelled its own job), and a row in `pages/factory/clients` reads "Cancelled by Invoice bot"
- [x] 5. Design system updated (UI) — N/A: no new component; the row note, inline message and history reuse `job-list`, `inline-message` and the job page
- [x] 6. Detailed design written — [lifecycle/cancel](../detailed-designs/lifecycle/cancel/README.md) (clients, `CancelledBy`, class diagram)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `ClientCancelTests.cs` (7 tests, two nodes for AC1): first a token got `403` on cancel; the app's row and job page specs
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Decisions made while building it:
  - `JobCancelRequested` carries the client as it is when it cancels; the first request is the one kept, since a second records nothing.
  - A cancel from the app still records no one, so its row reads "Cancelled", as before; the Factory design's "Cancelled by Ada" names a person, which the app does not know.
  - The app's specs for the row and the page were written with the change rather than before it; the acceptance tests came first.

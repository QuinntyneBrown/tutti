# 098 — Clients submit jobs and see only their own

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 3 days

Epic: [094 — Client tokens](094-epic-client-tokens.md)

## Goal

A client posts a job to the existing `POST /api/jobs` with its token. Every computer records which client sent the job, and the client lists, reads and finds again only the jobs it sent.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-062](../specs/L2.md#l2-062-clients-submit-jobs-and-see-only-their-own) — Clients submit jobs and see only their own (AC1-AC6)
- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job: a client submits through this route, with no CSRF token
- [L2-021](../specs/L2.md#l2-021-deduplicate-active-jobs) — Deduplicate active jobs: a client job's identity includes the client's ID

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/client-jobs/README.md`

## Depends on

- [096 — Sign in with a client token](096-sign-in-with-a-client-token.md)
- [011 — Submit a job through the API](011-submit-a-job.md)
- [012 — Query jobs and job history](012-query-jobs.md)
- [013 — Deduplicate active jobs on one node](013-deduplicate-active-jobs.md)
- [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md)

## Scope

- `client: { id, name, kind }` on `JobCreated`, with `kind` `web` for a token with allowed web origins and `cli` otherwise, projected into the job and replicated; `GET /api/jobs` and `GET /api/jobs/{id}` return it.
- Client routes: `POST /api/jobs`, `GET /api/jobs`, `GET /api/jobs/{id}` and `GET /api/jobs/{id}/events` (the JSON history); `404` for jobs the client did not send; retry stays an owner route.
- A client scope on the list query, with its filters, order and cursor paging unchanged.
- The client's ID in the deduplication identity; `dependsOn` limited to the client's own jobs.

## Out of scope

- Showing the client on the Jobs page: [099](099-jobs-page-shows-client.md).
- Output format, time limit and schema: [101](101-job-time-limit.md) to [103](103-json-output-schema.md).
- Cancel: [104](104-clients-cancel-own-jobs.md). Idempotency keys: [105](105-one-key-one-job.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-062 AC1**: Given a valid token for "Invoice bot", when it posts a valid draft to `/api/jobs` with no cookie and no `X-CSRF-Token`, then the response is `202` as in L2-020, and within 1 s the job's `client` is `{ id, name: "Invoice bot", kind: "cli" }` on this computer and on every online peer.
- **L2-062 AC2**: Given "Invoice bot" sent 3 jobs, "Report bot" sent 2 and the UI sent 1, when "Invoice bot" calls `GET /api/jobs` (for example after a reload), then it gets exactly its 3 jobs, newest first, and the UI session gets all 6.
- **L2-062 AC3**: Given a job sent by "Report bot" or from the UI, when "Invoice bot" calls `GET /api/jobs/{id}` or `GET /api/jobs/{id}/events` for it, then the response is `404`.
- **L2-062 AC4**: Given "Invoice bot" and "Report bot" post the same draft while the first job is `Queued`, then two jobs exist, one for each client; given "Invoice bot" posts it again, then it gets its own job back with `deduplicated: true`.
- **L2-062 AC5**: Given "Invoice bot" posts a draft whose `dependsOn` names a job that "Report bot" sent, then the response is `400` with error code `unknown-dependency`.
- **L2-062 AC6**: Given a valid token, when it calls `POST /api/jobs/{id}/retry` for its own failed job, then the response is `403`.
- Regression: L2-020 AC1-AC4 and L2-021 AC1-AC3 still pass for drafts from the UI session.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-020 (a client submits with its token alone) and L2-021 (the client's ID in the identity)
- [x] 2. Journeys updated at start — J19 stays 19 days; 16% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written — [clients/client-jobs](../detailed-designs/clients/client-jobs/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `ClientJobsTests.cs` (12 tests, three nodes for AC1): 11 failed first because jobs had no client and the job routes refused tokens; the regression suites for L2-020 and L2-021 still pass
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- `404`, not `403`, for other jobs, so a client cannot probe which job IDs exist.
- Jobs written before this slice have no `client` on `JobCreated`; they read as sent from the UI.
- Decisions made while building it:
  - A dependency on another sender's job gets the same `400` "There is no job <id>." as a missing one, so a client cannot probe for jobs.
  - The job keeps the client's name from when it was sent; a later rename changes only new jobs.
  - `POST /api/jobs/{id}/cancel` also refuses a token until [104](104-clients-cancel-own-jobs.md).
  - Jobs stored before the `client_id` column have no client, which is right: no client could have sent them.


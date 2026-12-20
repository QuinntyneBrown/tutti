# 105 — One idempotency key, one job

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 2.5 days

Epic: [100 — Client jobs API](100-epic-client-jobs-api.md)

## Goal

A client that sends the same job twice with one `Idempotency-Key`, for example after a lost answer, gets one job, and the owner sees that it arrived twice.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-068](../specs/L2.md#l2-068-one-idempotency-key-one-job) — One idempotency key, one job (AC1-AC7)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/jobs/idempotency/README.md`
- Magic Patterns: the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen, job `sent-twice` (the **Key** fact and the note), and the row's "sent 2×" in the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen.

## Depends on

- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)
- [099 — The Jobs page and the job's page show each job's client](099-jobs-page-shows-client.md)

## Scope

- An `idempotency_keys` table (client, key, body hash, job ID, time), swept after 24 h.
- Checking the key and creating the job under the deduplication lock (L2-021), so requests sent at once make one job.
- The `Idempotency-Replayed` header, `422 idempotency-key-reused`, and the key format check.
- The key on `JobCreated`, and a ledger event for each repeat, so every computer shows the key and when it arrived.
- The row's "sent 2×" and, on the job's page, the **Key** fact and the note "Sent 2 times, kept as one job."

## Out of scope

- Keys for the UI session.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-068 AC1**: Given "Invoice bot" posted a draft with `Idempotency-Key: inv-2041`, when it posts the same draft with the same key again, even after the job has `Succeeded`, then the response is `202` with the same `jobId`, `deduplicated: true` and `Idempotency-Replayed: true`, and the ledger holds one `JobCreated`.
- **L2-068 AC2**: Given 10 identical requests with the same key sent at the same moment, when they have all been answered, then one job exists, and all 10 answers carry its `jobId`.
- **L2-068 AC3**: Given `inv-2041` was used, when the same client posts a different draft with it, then the response is `422` with error code `idempotency-key-reused`, and no job is made.
- **L2-068 AC4**: Given "Invoice bot" used the key `inv-2041`, when "Report bot" posts a draft with that key, then a new job is made for "Report bot".
- **L2-068 AC5**: Given the key was first used 24 h and 1 minute ago, when it is sent again, then a new job is made; given the node restarted after the key was first used, within the 24 h, then the first job is returned.
- **L2-068 AC6**: Given a key of 129 characters, or one with a space, when it is sent, then the response is `400`.
- **L2-068 AC7**: Given a key that arrived twice, when the job is shown on this computer or on a peer, then its Jobs row reads "sent 2×", and its detail shows the key, both arrival times and the note "Sent 2 times, kept as one job."

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-068 Implemented
- [x] 2. Journeys updated at start — J19 stays 19 days; 87% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — Job Detail `sent-twice` (job e510: the Key fact with both arrival times, and the info note) and the Factory row's "sent 2×" match AC7
- [x] 4. HTML mocks match the design (UI) — new `pages/job/sent-twice`, and "sent 2×" on Invoice bot's row in `pages/factory/clients`; differences in [docs/mocks/README.md](../mocks/README.md)
- [x] 5. Design system updated (UI) — the [job list](../design-system/components/job-list.html) page shows the "sent 2×" tag; `JobRow.sentTimes` in `@tutti/components`
- [x] 6. Detailed design written — [jobs/idempotency](../detailed-designs/jobs/idempotency/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `IdempotencyKeyTests.cs` (13 tests, two nodes for AC7): first the table did not exist and the header was ignored; the library row, row view and job page specs; e2e axe on a job sent twice
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Unlike `dedupKey` (L2-021), which only finds active jobs, a key returns its job whatever the job's status, for 24 h.
- Decisions made while building it:
  - The key is checked and the job made under the lock that already serialises submissions and deduplication, so ten requests at once make one job without a database constraint race.
  - The body hash is SHA-256 of the body's JSON text as sent: the same bytes are the same request.
  - `JobKeyReceived` applies to a finished job too, so a repeat after `Succeeded` still shows as an arrival.
  - Only a client token's key is used; the app's session never sends one.
  - Error code `idempotency-key-invalid` for a malformed key (AC6 asks only for `400`).

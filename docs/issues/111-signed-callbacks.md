# 111 — Signed callbacks when a job finishes, fails or is cancelled

**Status:** Open · **Type:** Slice · **Journey:** J20 · **Effort:** 3.5 days

Epic: [107 — Live updates for clients](107-epic-live-updates.md)

## Goal

A client gives a callback address and a secret with a job, and gets a signed `POST` when the job finishes, fails or is cancelled. The job's page shows each attempt.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-073](../specs/L2.md#l2-073-signed-callbacks) — Signed callbacks (AC1-AC8)
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local: the callback secret never leaves the computer that took the job

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/callbacks/README.md`
- Magic Patterns: the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen's **Callback** section (jobs `callback-sent`, `running` for Not sent yet, `from-app` for none).

## Depends on

- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)
- [102 — Choose a job's output format and read its output](102-output-format-and-read-output.md)
- [099 — The Jobs page and the job's page show each job's client](099-jobs-page-shows-client.md)

## Scope

- `callback` in a client's draft. The secret is kept in a local `callbacks` table on the computer that took the job, never in the ledger; the URL is on `JobCreated`.
- The address rule at submit and again at delivery, after resolving the name; no redirects; a 10 s timeout.
- The payload, `Tutti-Delivery` and the `Tutti-Signature` header (`t=…,v1=…`).
- Each attempt (time and result) and the state written to the ledger; `callback: { url, state, attempts }` on `GET /api/jobs/{id}`.
- The job's page: the **Callback** section with `POST <url>`, the state and the attempts.

## Out of scope

- Retries and **Send callback again**: [112](112-retry-callbacks.md).
- Callbacks to addresses outside this computer and the home network.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-073 AC1**: Given a job with a callback to a receiver on `127.0.0.1`, when it succeeds, then within 2 s the receiver gets one `POST` with `type: "job.succeeded"`, the result with its output, and a `Tutti-Signature` that verifies with the secret.
- **L2-073 AC2**: Given a job that fails and a job that is cancelled, when they end, then their callbacks have `type` `job.failed` and `job.cancelled`.
- **L2-073 AC3**: Given the received body is changed by one byte, when its signature is checked with the secret, then it does not verify.
- **L2-073 AC4**: Given `callback.url` `https://example.com/hook` or `http://8.8.8.8/hook`, when the draft is posted, then the response is `400` with error code `callback-url-not-local`; given a `.local` name that resolves to a public address when the job ends, then nothing is sent, and `callback.state` is `failed`.
- **L2-073 AC5**: Given a job with a callback secret ran on a peer, when the ledger, the peers' databases, the logs and every API answer are searched for the secret, then it is not found.
- **L2-073 AC6**: Given the receiver answers `302` with another address, when the callback is sent, then the redirect is not followed.
- **L2-073 AC7**: Given the client's token is revoked before its job ends, when the job ends, then no callback is sent.
- **L2-073 AC8**: Given a callback that was delivered, when the job's page is open on this computer or on a peer, then its Callback section reads **Sent**, with `POST <url>` and the attempt's time and "200 OK in <n> ms".

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — designed in [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V); confirm it against the acceptance tests
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The address rule matches the inbound one ([115](115-home-network-access.md)): this computer and the home network only, never the internet.
- The client chooses the secret. Only Tutti and the client know it, so a valid signature shows that the callback came from Tutti.

# 096 — Sign in with a client token

**Status:** Completed · **Type:** Slice · **Journey:** J18 · **Effort:** 2 days

Epic: [094 — Client tokens](094-epic-client-tokens.md)

## Goal

A client program proves who it is with `Authorization: Bearer <token>`. `GET /api/client` answers with its name, and every route that is not a client route refuses it.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-060](../specs/L2.md#l2-060-sign-in-with-a-client-token) — Sign in with a client token (AC1-AC6)
- [L2-047](../specs/L2.md#l2-047-local-api-protection) — Local API protection: a request with a client token skips the CSRF check (a browser never sends the header by itself)
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local: the redaction rules gain the `tutti_` token format

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/client-sign-in/README.md`

## Depends on

- [095 — Create and name client tokens in Settings](095-create-client-tokens.md)
- [017 — Redact credentials from output and logs](017-redact-credentials.md)

## Scope

- Bearer authentication in front of the API: look up the token by its hash, compare in constant time, and put the client on the request.
- An allowlist of client routes: only `GET /api/client` in this slice ([098](098-clients-submit-and-see-own-jobs.md), [104](104-clients-cancel-own-jobs.md) and [108](108-job-event-stream.md) add theirs); `403` for a token everywhere else.
- `401` with `WWW-Authenticate`; at most 10 failed checks a minute from one address, then `429` with `Retry-After`.
- `lastUsedAt` written at most once a minute.
- A redaction rule for client tokens in agent output and logs.

## Out of scope

- The token in a stream address: [108](108-job-event-stream.md).
- Calls from the home network: [115](115-home-network-access.md).
- CORS for web apps: [117](117-cors-per-client-token.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-060 AC1**: Given a valid token for "Invoice bot", when `GET /api/client` is called with `Authorization: Bearer <token>` and no cookie, then the response is `200` with `{ id, name: "Invoice bot" }`, and within 60 s Settings shows the token as used "just now".
- **L2-060 AC2**: Given no `Authorization` header, when `GET /api/client` is called, then the response is `401` with `WWW-Authenticate: Bearer realm="tutti"`; given a made-up token, then the response is `401` with `error="invalid_token"`.
- **L2-060 AC3**: Given 10 requests with wrong tokens from one address within 60 s, when an 11th arrives from that address with a valid token, then the response is `429` with `Retry-After`; after 60 s the valid token works.
- **L2-060 AC4**: Given a valid token, when it calls `GET /api/node/settings`, `GET /api/peers` or `POST /api/factory/leave`, then each answers `403`, and nothing changes.
- **L2-060 AC5**: Given two requests with the same valid token, one with `User-Agent: curl/8.7` and one with no `User-Agent`, when each calls `GET /api/client`, then both get the same answer.
- **L2-060 AC6**: Given an agent prints a client token, when its output is stored and streamed, then every copy shows `[REDACTED]`; given a failed sign-in, when the logs are searched for the token sent, then it is not found.
- Regression: L2-047 AC1-AC4 still pass for the UI session.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-047 (a client request skips the Origin and CSRF checks) and L2-048 (client tokens among the redacted formats)
- [x] 2. Journeys updated at start — J18 stays 7.5 days; 73% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written — [clients/client-sign-in](../detailed-designs/clients/client-sign-in/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `ClientSignInTests.cs` (18 tests): 16 failed because `/api/client` and the token check didn't exist, then all passed; the Clients page spec shows "just now" after the `client-tokens` scope
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Test by hand on this computer: `curl -H "Authorization: Bearer $TUTTI_TOKEN" http://localhost:7700/api/client`.
- Decisions made while building it:
  - A token that is malformed or not sent as `Bearer` counts as a failed check, like an unknown one.
  - The lock-out applies to the address, so a valid token from a locked address also gets `429` (AC3); a locked address is told how long to wait in `Retry-After`.
  - `GET /api/events` is not a client route: clients get their own stream with [108](108-job-event-stream.md).
  - Signing in publishes the `client-tokens` scope when it writes `lastUsedAt`, so an open Settings page shows the use within a second, not only on its next load.


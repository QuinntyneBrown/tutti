# 096 — Sign in with a client token

**Status:** Open · **Type:** Slice · **Journey:** J18 · **Effort:** 2 days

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Test by hand on this computer: `curl -H "Authorization: Bearer $TUTTI_TOKEN" http://localhost:7700/api/client`.

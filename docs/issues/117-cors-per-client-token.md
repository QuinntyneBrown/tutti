# 117 — Allow each web app's origin, set per client token (CORS)

**Status:** Completed · **Type:** Slice · **Journey:** J21 · **Effort:** 2.5 days

Epic: [113 — Client programs on the home network](113-epic-home-network.md)

## Goal

The owner lists the web app addresses each token may be used from. A web app at one of them can call Tutti from the browser, and no other site can.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-078](../specs/L2.md#l2-078-web-app-origins-per-client-token-cors) — Web app origins per client token (CORS) (AC1-AC6)
- [L2-061](../specs/L2.md#l2-061-rename-and-revoke-client-tokens) — Rename and revoke client tokens: the client's drawer gains **Allowed web origins**
- [L2-047](../specs/L2.md#l2-047-local-api-protection) — Local API protection: the own-origin rule for the UI session does not change
- [L2-058](../specs/L2.md#l2-058-local-install-at-httpstuttilocal) — Local install at https://tutti.local: the gateway passes a client request's `Origin` through

## Design

- Detailed design, written at step 6: `docs/detailed-designs/home-network/cors/README.md`
- Magic Patterns: the [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy) screen's drawer (overlay `client`, with `invalid` for a bad origin) and the table's "<n> web origins".

## Depends on

- [097 — Rename and revoke client tokens](097-rename-and-revoke-client-tokens.md)
- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)

## Scope

- `allowedOrigins` on tokens, checked by the rules of L2-078, set by `POST` and `PATCH /api/client-tokens`.
- Preflight and response headers on client routes only; `403` for an origin the token does not list.
- The gateway keeps the `Origin` of a request with a token, instead of refusing it.
- A Playwright test: a page served from a second origin by a local static server calls the node with a token.
- The drawer's **Allowed web origins** list with **Add origin** and remove buttons, and the table's origin count.

## Out of scope

- Cross-origin `EventSource` from a phone, end to end: [129](129-web-app-example.md).
- Setting origins in the New client dialog: the design sets them in the drawer only.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-078 AC1**: Given the token "Phone app" allows `https://app.home.local:8443`, when a page at that origin calls `fetch('https://tutti.local/api/jobs', { headers: { Authorization: 'Bearer <token>' } })`, then the preflight answers `204`, and the page receives the client's jobs.
- **L2-078 AC2**: Given a page at `https://other.home.local`, when it makes the same call, then the preflight answers `403`, the browser blocks the call, and no job data reaches the page.
- **L2-078 AC3**: Given "Phone app" allows `https://app.home.local:8443` but "Report bot" does not, when that page sends the token of "Report bot", then the response is `403` with the message above.
- **L2-078 AC4**: Given an allowed origin, when its page calls `GET /api/node/settings`, then the answer has no CORS headers.
- **L2-078 AC5**: Given the owner enters `kitchen.local/app`, `https://app.home.local/path`, `*` or an 11th origin, when they add it, then the field reads "Enter an origin like https://kitchen.local:5173 — scheme and host, no path." and nothing is saved, and the API answers such a list with `400`.
- **L2-078 AC6**: Given the owner adds an origin, when the page tries again 1 s later, then its calls pass.
- Regression: L2-047 AC3, a `POST /api/jobs` from the UI session with `Origin: https://attacker.example` still gets `403`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-078 Implemented; L2-061, L2-047 and L2-058 notes
- [x] 2. Journeys updated at start — J21 (now 86%)
- [x] 3. Magic Patterns design confirmed (UI) — designed in [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy): the `client` drawer's Allowed web origins and the table's count
- [x] 4. HTML mocks match the design (UI) — `dialogs/client` with origins, `invalid-origin` and `no-origins`; mocks README note 11
- [x] 5. Design system updated (UI) — Entry list page and `.client-drawer__origins`; `tutti-entry-list` in the library
- [x] 6. Detailed design written — [home-network/cors](../detailed-designs/home-network/cors/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `WebOriginsTests`, `WebOriginsBrowserTests`, `tests/web-origins.test.mjs`, the drawer and Entry list specs, and e2e
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Completed on 2026-12-20. The preflight is checked against every active token, because a browser sends no token in one; the call itself is checked against its own token. The browser test serves its pages from `127.0.0.1` on two free ports rather than `*.home.local` names, so it runs without DNS.

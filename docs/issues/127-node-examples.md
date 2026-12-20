# 127 — Node.js examples

**Status:** Completed · **Type:** Slice · **Journey:** J23 · **Effort:** 1.5 days

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

Node.js examples with no dependencies submit and wait, follow a stream with resume, and check callback signatures; the reference shows how to make Node.js trust Tutti's certificate.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-086](../specs/L2.md#l2-086-nodejs-examples) — Node.js examples (AC1-AC3)

## Design

- Design: the examples and their test run on the test node fixture from [125](125-client-api-reference.md).
- **Examples** (`docs/client-api/examples/node/`, ES modules for Node.js 20 or later, no dependencies): `tutti.mjs` reads `TUTTI_URL` and `TUTTI_TOKEN`. Its `api()` calls Tutti with `fetch`, which trusts `NODE_EXTRA_CA_CERTS`, and throws `TuttiError` with Tutti's own words on a refusal; plain-text gateway answers are read too. Its `run()` names an untrusted certificate, a refusal or an unreachable Tutti in one line, with exit code 1. `whoami.mjs` uses `node:https` with `ca` from `TUTTI_CA_CERT`, to show the TLS options. `submit-and-wait.mjs` keeps one `Idempotency-Key` for every try, retries lost connections and `429`, `502` and `503` (1, 2, 4 and 8 s apart), and polls the job every second. `follow.mjs` parses SSE from the response body, keeps the last `id` and reconnects with `Last-Event-ID` after a drop or 60 s of silence; on `reset` it counts lines from the start again and skips those already printed. `callback-server.mjs` reads the raw body, checks the signature with `createHmac` and `timingSafeEqual` within 5 minutes, and drops repeats by `Tutti-Delivery`.
- **Test** (`NodeExamplesTests`): each example runs with `node` and only `PATH`, `TUTTI_URL`, `TUTTI_TOKEN` and `NODE_EXTRA_CA_CERTS` (`whoami.mjs` also with `TUTTI_CA_CERT` alone, and with neither), against `DocsNode`. The follow test cuts its connection through `TcpRelay`, as in 126. The callback test lets Tutti call the server, then sends a callback captured from Tutti, as it is and with one byte changed. `ExampleProcess` (in `Support/`) runs every example, curl's included.

## Depends on

- [125 — Client API reference and OpenAPI document](125-client-api-reference.md)

## Scope

- `docs/client-api/examples/node/`: submit and wait, follow with resume, a callback server.
- Certificates: `NODE_EXTRA_CA_CERTS`, or the authority in the request's TLS options.
- A test that runs every example against the test node fixture, as part of `npm test`.

## Out of scope

- TypeScript types or an npm package.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-086 AC1**: Given a test node with a fake agent and a certificate from a test authority, when each example runs with `TUTTI_URL`, `TUTTI_TOKEN` and `NODE_EXTRA_CA_CERTS` set, then it exits 0 and prints what the reference says it prints.
- **L2-086 AC2**: Given the callback server receives a body changed by one byte, then it answers `401` and logs "bad signature".
- **L2-086 AC3**: Given the stream example, when the test drops its connection mid-job, then it prints every line exactly once.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-086 Implemented
- [x] 2. Journeys updated at start — J23 (now 79%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: documentation, no change to the UI
- [x] 4. HTML mocks match the design (UI) — N/A: documentation, no change to the UI
- [x] 5. Design system updated (UI) — N/A: documentation, no change to the UI
- [x] 6. Detailed design written — recorded under Design above
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `NodeExamplesTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Completed on 2026-12-20, tested with Node.js 24.

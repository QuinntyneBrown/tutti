# 127 — Node.js examples

**Status:** Open · **Type:** Slice · **Journey:** J23 · **Effort:** 1.5 days

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

Node.js examples with no dependencies submit and wait, follow a stream with resume, and check callback signatures; the reference shows how to make Node.js trust Tutti's certificate.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-086](../specs/L2.md#l2-086-nodejs-examples) — Node.js examples (AC1-AC3)

## Design

- Design: the examples and their test run on the test node fixture from [125](125-client-api-reference.md).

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: documentation, no change to the UI
- [x] 4. HTML mocks match the design (UI) — N/A: documentation, no change to the UI
- [x] 5. Design system updated (UI) — N/A: documentation, no change to the UI
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.

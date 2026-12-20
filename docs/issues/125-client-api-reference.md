# 125 — Client API reference and OpenAPI document

**Status:** Open · **Type:** Slice · **Journey:** J23 · **Effort:** 3 days

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

Someone writing a client program reads one page to learn the whole client API, next to an OpenAPI document that a test keeps true.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-084](../specs/L2.md#l2-084-client-api-reference) — Client API reference (AC1-AC4)

## Design

- Design: the reference is the deliverable. The test node fixture and the contract test are described in this issue's Scope, and step 6 records them here.

## Depends on

- [112 — Retry callbacks until the client answers](112-retry-callbacks.md)
- [117 — Allow each web app's origin, set per client token (CORS)](117-cors-per-client-token.md)
- [123 — tutti follow](123-tutti-follow.md)

## Scope

- `docs/client-api/README.md`, the reference, and `docs/client-api/openapi.yaml`, OpenAPI 3.1 for every client route.
- A test node fixture for the docs tests: a node with a fake agent profile, behind the gateway with a test certificate authority, started by `npm test`.
- A contract test that sends the documented requests and checks the answers against the documented schemas, and fails on a client route that the document lacks.
- A link check of the reference, and a link from the repository's `README.md`.

## Out of scope

- The examples: [126](126-curl-examples.md) to [129](129-web-app-example.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-084 AC1**: Given `openapi.yaml`, when a contract test runs it against a test node, then every documented route answers as documented, and every answer matches its documented schema.
- **L2-084 AC2**: Given a client route in the node that `openapi.yaml` does not describe, when the contract test runs, then it fails and names the route.
- **L2-084 AC3**: Given the reference, when its links are checked, then none is broken, and every error code a client route can return is listed.
- **L2-084 AC4**: Given the repository's `README.md`, when it is read, then it links to the client API reference.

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

- It depends on every slice of [107](107-epic-live-updates.md), [113](113-epic-home-network.md) and [118](118-epic-tutti-command.md); the last slice of each is listed above.

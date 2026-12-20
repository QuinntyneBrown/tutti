# 125 — Client API reference and OpenAPI document

**Status:** Completed · **Type:** Slice · **Journey:** J23 · **Effort:** 3 days

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

Someone writing a client program reads one page to learn the whole client API, next to an OpenAPI document that a test keeps true.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-084](../specs/L2.md#l2-084-client-api-reference) — Client API reference (AC1-AC4)

## Design

- Design: the reference is the deliverable. The test node fixture and the contract test are described in this issue's Scope, and step 6 records them here.
- **Test node fixture** (`backend/tests/Tutti.Acceptance/Support/DocsNode.cs`): a `TestNode` on a real port with the fake agent, behind the real gateway (`createGateway` from `scripts/lib/gateway.mjs`, started by `Support/docs-gateway.mjs` under Node) on `https://localhost:<port>`. The certificate comes from a `TestAuthority` made for the test, written as `tutti-ca.pem` in the fixture's folder for `TUTTI_CA_CERT` and its kind. The .NET suite of `npm test` starts it, so 126 to 129 reuse it.
- **Contract test** (`ClientApiContractTests`): `OpenApiDocument` reads `openapi.yaml` with YamlDotNet (pinned at 18.1.1 in the test project only, per ADR 0001) into JSON, and checks answers with JsonSchema.Net, which the node already uses, resolving each `$ref` inside the document. The test sends every request body example, provokes every documented answer, and checks its status, media type, required headers and schema; stream answers are read to `end` and each event's data is checked against the schema named in the media type's `x-events`. A documented answer that nothing provokes fails the test unless it is listed, with where it is checked instead. Every client route (`ClientRoutes.All`) must be documented, and nothing else.
- **Error codes**: `ClientProblemCodes` lists every `code` a client route can give; the parser and the job routes use its constants. The reference test checks that the reference's Errors section lists each code and every documented error status, that `openapi.yaml` lists the same codes, that every client route has its own heading, and that no link is broken.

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

- [x] 1. L1/L2 requirements added or updated — L2-084 Implemented
- [x] 2. Journeys updated at start — J23 (now 43%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: documentation, no change to the UI
- [x] 4. HTML mocks match the design (UI) — N/A: documentation, no change to the UI
- [x] 5. Design system updated (UI) — N/A: documentation, no change to the UI
- [x] 6. Detailed design written — recorded under Design above
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `ClientApiContractTests`, `ClientApiReferenceTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- It depends on every slice of [107](107-epic-live-updates.md), [113](113-epic-home-network.md) and [118](118-epic-tutti-command.md); the last slice of each is listed above.
- Completed on 2026-12-20. The answers were first captured from a node, then written into `openapi.yaml`; the contract test was checked by breaking the document on purpose (a missing required field, an undocumented field and a wrong type in a stream event), and each was caught.
- Two races found while running the whole suite were fixed here. `tutti follow` (123) could print "Tutti refused the request: Job not found" instead of "No job <id> for this token" when its stream request was refused while the follower was being stopped; it now stops quietly (`A_refused_stream_after_the_job_read_is_refused_does_not_change_the_message`). The test proxy (`DroppingProxy`) could miss a connection that `Down` should reset when the accepting task ran late; it now records each connection before it reads `Down`.

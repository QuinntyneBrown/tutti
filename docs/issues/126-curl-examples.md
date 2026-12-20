# 126 — curl examples

**Status:** Completed · **Type:** Slice · **Journey:** J23 · **Effort:** 1 day

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

Shell scripts show each client call with curl, including streams and checking a callback's signature, and the reference shows how to make curl trust Tutti's certificate on macOS, Linux and Windows.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-085](../specs/L2.md#l2-085-curl-examples) — curl examples (AC1-AC3)

## Design

- Design: the scripts and their test run on the test node fixture from [125](125-client-api-reference.md).
- **Scripts** (`docs/client-api/examples/curl/`): `tutti.sh` is read by the others. It checks `TUTTI_TOKEN`, sets `CURL_CA_BUNDLE` from `TUTTI_CA_CERT`, and defines `api`, which sends the `Authorization` header from a file descriptor (`--header @<(…)`), so the token is never an argument. Bodies are built with `jq -n`, never by pasting strings, so a prompt with quotes stays valid JSON. `follow.sh` reads the SSE lines itself, keeps the last `id`, and connects again with `Last-Event-ID` after a drop, 2 s later as the stream's `retry` says; `reset` clears it. `verify-signature.sh` computes the HMAC with `openssl dgst -sha256 -hmac`, which LibreSSL on macOS and OpenSSL on Linux both have.
- **Test** (`CurlExamplesTests`): each script runs under bash with only `PATH`, `TUTTI_URL`, `TUTTI_TOKEN` and `TUTTI_CA_CERT`, against `DocsNode`. The follow test puts `TcpRelay` (new in `Support/`), which passes TLS through unchanged, between the script and the gateway, cuts the connection after the first line, and expects every line once and a second connection. The signature test captures a real callback with `CallbackReceiver`, then changes one byte of its body. Another test checks that the reference names every script, and that its Certificates section has a curl command under a heading for each of macOS, Linux and Windows.

## Depends on

- [125 — Client API reference and OpenAPI document](125-client-api-reference.md)

## Scope

- `docs/client-api/examples/curl/*.sh`, each described in the reference.
- Certificates: `--cacert`, `CURL_CA_BUNDLE`, the macOS system curl, and Windows `curl.exe` with `--ssl-no-revoke`.
- A test that runs every script against the test node fixture, as part of `npm test`.

## Out of scope

- PowerShell `Invoke-RestMethod` examples.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-085 AC1**: Given a test node with a fake agent and a certificate from a test authority, when each script runs with only `TUTTI_URL`, `TUTTI_TOKEN` and `TUTTI_CA_CERT` set, then it exits 0 and prints what the reference says it prints.
- **L2-085 AC2**: Given the signature-checking script and a callback body changed by one byte, when it runs, then it reports a bad signature and exits 1.
- **L2-085 AC3**: Given the reference, when its certificate section is read, then it shows the curl commands for macOS, Linux and Windows.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-085 Implemented
- [x] 2. Journeys updated at start — J23 (now 57%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: documentation, no change to the UI
- [x] 4. HTML mocks match the design (UI) — N/A: documentation, no change to the UI
- [x] 5. Design system updated (UI) — N/A: documentation, no change to the UI
- [x] 6. Detailed design written — recorded under Design above
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `CurlExamplesTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- On Windows, `curl.exe` needs `--ssl-no-revoke` with the local authority, which publishes no revocation list; this was seen on the Windows install.
- Completed on 2026-12-20. macOS's `/usr/bin/curl` was checked against `https://tutti.local` on the installed computer: it trusts Tutti through the keychain with no `--cacert`. The Windows commands follow the note above; they were not run on this Mac.

# 007 — Protect the local API

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 3 days

Epic: [003 — Node foundation (walking skeleton)](003-epic-node-foundation.md)

## Goal

Only the UI served by the node can call its API: other websites, DNS-rebinding hosts and requests without a CSRF token are refused.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-047](../specs/L2.md#l2-047-local-api-protection) — Local API protection (AC1-AC4)

## Design

- [Detailed design](../detailed-designs/node-host/local-api-protection/README.md)

## Depends on

- [005 — Serve the UI and API on loopback](005-local-web-host.md)

## Scope

- `__Host-Tutti` session cookie issued with the app shell; CSRF token in `X-CSRF-Token` on mutating requests.
- Host header allow-list (`localhost`, `127.0.0.1`, `[::1]` on the configured port) and Origin checks.
- CSP, `X-Content-Type-Options: nosniff` and `Referrer-Policy: no-referrer` on HTML responses.
- Angular HTTP interceptor that sends the CSRF token.

## Out of scope

- Rate limiting of join attempts (slice 039).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-047 AC1-AC4, one acceptance test each.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Refused hosts get `421 Misdirected Request`; refused origins and tokens get `403` with problem details.
- The CSP adds a per-response style nonce so Angular's component styles load; critical-CSS inlining is off in production builds.
- Checked by hand against a running node with curl: cookies, CSP nonce, 403 without token, pass with token, 421 for a rebinding host. A real-browser check of the app under the CSP is part of slice 020.

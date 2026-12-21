# 158 — Let allowed web apps read failed client checks

**Status:** Completed · **Type:** Slice · **Journey:** J21 · **Effort:** 1 day

## Goal

An authorized browser app can distinguish a rejected token from a temporary lockout or lost network.

## Requirements

- [L2-078](../specs/L2.md) — Web app origins, AC7

## Design

- [Detailed design](../detailed-designs/home-network/cors/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — HTTP response headers only, no UI change.
- [x] 4. N/A — HTTP response headers only, no UI change.
- [x] 5. N/A — HTTP response headers only, no UI change.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The first 401 lacked Access-Control-Allow-Origin. All 18 origin cases now pass. An isolated Chromium run read ten 401 responses followed by 429 and the retry interval, without locking out the installed node. The deployed Baton test also identified a revoked token while another active token allowed its origin. Removing the last grant intentionally blocks preflight. npm test passed all suites with 12 optional integration cases skipped.

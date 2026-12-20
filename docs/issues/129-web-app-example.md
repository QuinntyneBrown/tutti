# 129 — Web app example for a phone, tablet or computer

**Status:** Open · **Type:** Slice · **Journey:** J21 · **Effort:** 2 days

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

A small static web app, opened on a phone, tablet or computer, submits a job, follows it live with `EventSource`, shows its output, cancels, and finds its jobs again after a reload.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-088](../specs/L2.md#l2-088-web-app-example) — Web app example (AC1-AC5)

## Design

- Design: the example and its Playwright test are described in this issue's Scope; step 6 records them here.

## Depends on

- [125 — Client API reference and OpenAPI document](125-client-api-reference.md)
- [116 — Show the owner how to trust the certificate on each device](116-trust-certificate-on-devices.md)
- [117 — Allow each web app's origin, set per client token (CORS)](117-cors-per-client-token.md)

## Scope

- `docs/client-api/examples/web/`: plain HTML, CSS with BEM class names, and JavaScript with no framework.
- A Playwright test on an allowed origin against the test node fixture, at 320 px, 375 px and desktop widths, with axe and a dropped stream.
- A manual check on a phone or tablet on the Wi-Fi, recorded in the Notes.

## Out of scope

- A packaged or hosted web app.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-088 AC1**: Given the page on an allowed origin and a test node, when a prompt is submitted, then the job's output lines appear live, and its final output is shown.
- **L2-088 AC2**: Given the page is reloaded, when it loads, then the job is in its list with its status.
- **L2-088 AC3**: Given the test drops the stream mid-job, when the browser reconnects, then the page shows every line exactly once.
- **L2-088 AC4**: Given a viewport 320 px or 375 px wide, when the page is used, then nothing scrolls sideways, every control can be reached by keyboard, and axe reports no serious or critical violations.
- **L2-088 AC5**: Given a phone or tablet on the Wi-Fi that trusts the certificate, when it opens the example and runs a job, then the job's output shows (a manual check, recorded in the issue).

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: sample code for client authors, not a Tutti screen; it follows BEM and the design tokens, but has no Magic Patterns design
- [x] 4. HTML mocks match the design (UI) — N/A: sample code for client authors, not a Tutti screen; it follows BEM and the design tokens, but has no Magic Patterns design
- [x] 5. Design system updated (UI) — N/A: sample code for client authors, not a Tutti screen; it follows BEM and the design tokens, but has no Magic Patterns design
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.

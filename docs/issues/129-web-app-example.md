# 129 — Web app example for a phone, tablet or computer

**Status:** Completed · **Type:** Slice · **Journey:** J21 · **Effort:** 2 days

Epic: [124 — Client API docs and examples](124-epic-client-api-docs.md)

## Goal

A small static web app, opened on a phone, tablet or computer, submits a job, follows it live with `EventSource`, shows its output, cancels, and finds its jobs again after a reload.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-088](../specs/L2.md#l2-088-web-app-example) — Web app example (AC1-AC5)

## Design

- Design: the example and its Playwright test are described in this issue's Scope; step 6 records them here.
- **Web app** (`docs/client-api/examples/web/`): `index.html` has four panels, Connect, New job, the job on show and Your jobs, plus one `role="alert"` notice. `app.css` uses BEM blocks (`app`, `panel`, `form`, `button`, `notice`, `status`, `job`, `jobs`) on a copy of the design tokens it needs, dark by default and light under `prefers-color-scheme: light`. `app.js` keeps the address and token in `sessionStorage` and signs in again on load. It sends with one `Idempotency-Key` per prompt, from `crypto.getRandomValues` where `randomUUID` is missing (a page on a plain `http://` home address is not a secure context). It follows a job with `EventSource` and `?access_token=`: the browser reconnects by itself with `Last-Event-ID`, `reset` clears the lines, and `end` closes the source so it does not reconnect. A failed `fetch` names the three causes the browser hides: address, certificate, allowed origin.
- **Test** (`WebExampleTests`, driving `Browser/web-example.mjs` through the frontend's Playwright and `@axe-core/playwright`): the folder is served from `http://127.0.0.1:<port>`, which the test allows on the token, and the page talks to `DocsNode` through `TcpRelay`. The browser accepts the test authority's certificate (`ignoreHTTPSErrors`); trusting it on a real device is AC5's manual check. The script connects, sends and waits for the first line. The test cuts the stream and releases the agent; the page must then show the three lines once and the result. After a reload the job must be listed as Succeeded. At 320 px, 375 px and 1280 px, in dark and light, there must be no sideways scrolling, no serious or critical axe violation (WCAG 2.2 AA tags, as in the app), and every visible control must be reached by Tab. Last, a queued job is cancelled from the page.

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

- [x] 1. L1/L2 requirements added or updated — L2-088 Implemented
- [x] 2. Journeys updated at start — J21 (now 100%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: sample code for client authors, not a Tutti screen; it follows BEM and the design tokens, but has no Magic Patterns design
- [x] 4. HTML mocks match the design (UI) — N/A: sample code for client authors, not a Tutti screen; it follows BEM and the design tokens, but has no Magic Patterns design
- [x] 5. Design system updated (UI) — N/A: sample code for client authors, not a Tutti screen; it follows BEM and the design tokens, but has no Magic Patterns design
- [x] 6. Detailed design written — recorded under Design above
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `WebExampleTests` (AC1-AC4)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Completed on 2026-12-20 for AC1-AC4, which the test checks in Chromium.
- Manual check on a phone or tablet on the Wi-Fi (AC5): not yet made. It is the owner's to make, with home network access on and the certificate trusted on the device: follow the steps under A web app in the reference, run a job, and check that its output shows.
- With Chromium added, the whole suite failed now and then in timing-sensitive tests that ran beside the example tests. The four example test classes now run alone, after the rest, in a new `Examples` collection, as the multi-node soak tests already do (`Soak`). `AntiEntropyTests`, whose large-request test drives node time against real time and had failed in about 3 of 15 whole runs, joined `Soak`. Two whole `npm test` runs then passed.

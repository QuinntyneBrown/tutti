# 086 — Remaining visual differences from Magic Patterns

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

## Goal

Close the differences from the Magic Patterns Factory and Welcome screens that the parity pass in [085](085-ui-parity-pass.md) left open, mostly where the node does not yet serve the data the design shows.

## Requirements

- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list (Wi-Fi name in the header)
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (repository and output tones)
- [L2-039](../specs/L2.md#l2-039-computers-panel) — Computers panel (CPU and latency)
- [L2-035](../specs/L2.md#l2-035-factory-onboarding-page) — Welcome (Wi-Fi name in the listen line)

## Design

- Magic Patterns: design **Tutti App**, screens **Factory** (`nYebts8Y4KGQHa4cuTVSVK`) and **Welcome** (`xjQMd3mssuSXWvXk3n6HDh`).

## Scope

- Header and Welcome: show the Wi-Fi name ("Studio · Harbour Labs 5G", "listening on 239.42.0.7:5310 · Harbour Labs 5G"). The node must read the SSID from the OS (macOS, Linux, Windows) and serve it in `GET /api/health`.
- Computers panel: CPU meter for this computer and peers, and peer latency bars; today both read "—". Needs CPU sampling on the node and CPU and round-trip time in the presence announcement.
- Job detail: MP shows the repository as `harbourlabs/ledger-api @ main`; the app shows the full URL. Decide (spec) whether to shorten it, as the job rows now do.
- Output log: MP tints lines by content (file writes in the default ink, "Passed!" in ok green, failures in Signal). The library and design system have `output-log__text--strong` / `--ok`; the app does not classify lines. Specify the rule, then apply it.
- MP sorts the jobs list by column (Blocked, Queued, Running, Done); check the app's order against it in the same data.
- The final parity screenshots of issue 085 were taken before the last rebuild in some states: retake MP vs app pairs for every state (jobs alone and with peers, job detail running/done/failed, New job and Runs after, Settings with Leave and consent, Welcome with Create and Join, banners and the isolated state) in dark, light and at 375 px, and file any further difference here.
- Known: the app adds a History section in the job detail and a result count by the filters, which MP does not draw (behaviour from the specs; keep).

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parity tooling from 085 (mock API shaped like the real one, headless Chrome screenshots) is not in the repo; `frontend/e2e/visual-parity.spec.ts` holds the measured checks.

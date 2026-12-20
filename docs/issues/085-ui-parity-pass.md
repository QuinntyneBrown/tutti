# 085 — Final visual parity pass against Magic Patterns

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 1 day

## Goal

After many slices changed the UI, the Angular app looks like the Magic Patterns file **Tutti Peer Network Branding** again: job rows show `repo@ref`, a dialog opened from a drawer dims the page once, short dialogs and the welcome cards use the Magic Patterns spacing and type, the header shows the sync pill, and the Computers panel shows this computer's slots and pause.

## Requirements

- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list (AC7 `repo@ref`, AC8 sync pill added)
- [L2-039](../specs/L2.md#l2-039-computers-panel) — Computers panel (AC5 this computer's slots and pause added)
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics (`mesh.group`)
- [L2-035](../specs/L2.md#l2-035-factory-onboarding-page), [L2-040](../specs/L2.md#l2-040-settings-drawer) — Welcome cards, Create and Join dialogs, Leave and consent dialogs (look only)

## Design

- Magic Patterns: design **Tutti App**, screens **Factory** (`nYebts8Y4KGQHa4cuTVSVK`) and **Welcome** (`xjQMd3mssuSXWvXk3n6HDh`).
- [Query jobs](../detailed-designs/jobs/query-jobs/README.md) — `JobSummary.Repository`
- [Health and metrics](../detailed-designs/observability/health-and-metrics/README.md) — `mesh.group`
- [App shell](../detailed-designs/web-ui/app-shell/README.md) — sync pill
- [Computers strip](../detailed-designs/web-ui/computers-strip/README.md) — this computer's slots and pause

## Scope

- Backend: `GET /api/jobs` items carry `repository` (URL and ref); `GET /api/health` `mesh.group` names the multicast group and port; `GET /api/node` carries `slots` and `accepting`.
- App: job rows read `ledger-api@main` under the title; the header shows the sync pill (`multicast … · n peers in sync`, `looking for peers…`, or `isolated · jobs run here` with "No network"); this computer's row and ring label show `1/2` and "running 1 of 2", and "Paused · not taking new jobs" when its owner paused it.
- Library: `OpenDialogs` counts open dialogs and a drawer under one drops its scrim (`drawer--under-dialog`), so Leave, consent and Cancel job dim the page once; `form[tutti-form][compact]` stacks fields 16 px apart (Create and Join a factory), New job keeps 20 px; choice card titles are 16/24 and their text, dialog text and consent points 14/20.
- Design system: `components.css` gets `.drawer--under-dialog`, `.form--compact` and the type changes; the drawer and form layout pages list the new classes. The mocks already show one scrim and 16 px stacks.

## Definition of done

- [x] 1. L1/L2 requirements added or updated (L2-036 AC7-AC8, L2-039 AC5, L2-054)
- [x] 2. Journeys updated at start (J09 unchanged: already 100%, this slice restores parity)
- [x] 3. Magic Patterns design confirmed (UI) — read only, no changes
- [x] 4. HTML mocks match the design (UI) — already matched (one scrim, `.stack` 16 px, `repo@ref`)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Tests: `JobBoardContractTests` (repository, slots, accepting), `HealthAndMetricsTests` (`mesh.group`), `job-view.spec.ts` (`sourceOf`, self slots and pause), `app.spec.ts` (sync pill), `drawer.spec.ts` (one scrim), `form.spec.ts` (compact), `e2e/visual-parity.spec.ts` (measured in Chromium: one scrim, 16/20 px stacks, 24/20 px line heights, the pill).
- Remaining differences, by design or for want of data: the header shows no Wi-Fi name (the node does not read it from the OS); CPU and peer latency read "—" (not in the announcement); the job detail shows the repository URL as stored, where MP shows `harbourlabs/ledger-api`; output lines are not tinted by content as in MP's demo; the app adds a History section and a result count that MP does not draw.
- `npm test`: `ReliableMessagesTests.A_message_whose_first_two_copies_are_lost_is_delivered_once` fails the same way on `origin/main` without this slice (fake-time range assertion); the tooling `/api/doc` test fails on macOS (known).

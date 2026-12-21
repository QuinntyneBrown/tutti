# Tutti mocks

Static HTML mocks cover the factory, welcome, jobs, workflows and settings pages, along with their dialogs, drawers, toasts and banners. Each state is a separate file. Every mock links the design system's [`tokens.css`](../design-system/tokens/tokens.css) and [`components.css`](../design-system/assets/components.css), plus `assets/mock.css` for the mock chrome. See [the design system](../design-system/index.html).

The mocks implement the Magic Patterns file **Tutti Peer Network Branding**: the "Tutti App" design (screens "Factory" and "Welcome", shared parts in `shared/tutti/`) and the "Tutti Logo" sheet. Magic Patterns decides look and layout; the specs ([L2](../specs/L2.md)) decide behaviour. Screens, states, copy and cast are the Magic Patterns ones, state for state. The lockup and mark are inline SVG that follow the theme: five equal nodes on one shared ring, and the i-dot is the same node.

## How to open

- Open `index.html` from disk. It is the gallery of every screen and state.
- The theme follows the OS; dark is the design's default. Use the sun/moon button in the header (as in the product), the mock bar, the `t` key, or add `?theme=dark` / `?theme=light`.
- Add `?chrome=0` to hide the mock bar; the page then looks exactly like the product.
- Inter and JetBrains Mono load from Google Fonts, as in Magic Patterns; offline, the system fonts stand in.
- Re-check coverage and hygiene: `python3 .claude/skills/writing-html-mocks/scripts/check_mocks.py docs/mocks --write` (then point the generated `index.html` back at `../design-system/tokens/tokens.css`).

## Brand tokens

| Role | Dark | Light | Token |
|---|---|---|---|
| Ground (Night / Paper) | `#0E0D12` | `#F6F3EE` | `--color-bg-canvas` |
| Surface (dialogs, toasts, cards) | `#15141A` | `#FBFAF7` | `--color-bg-surface` |
| Raised (tags, selected tab, meter track) | `#1D1C23` | `#EFEBE4` | `--color-bg-subtle` |
| Line (1px separators, panel gaps) | `#29272F` | `#E2DDD4` | `--color-border-default` |
| Signal (logo nodes, ring nodes, running) | `#E8432A` | `#E8432A` | `--color-brand` |
| Signal strong (primary and danger buttons) | `#C9381F` | `#C9381F` | `--color-accent` |
| Signal as text | `#E8432A` | `#C9381F` | `--color-fg-accent` |
| OK / Warn | `#46B884` / `#E0A33A` | `#1F7F55` / `#9A6512` | `--color-success-fg` / `--color-warning-fg` |
| Type | Inter (words), JetBrains Mono (machine facts) | | `--font-family-sans`, `--font-family-mono` |

## Cast and catalog

<!--
Today: Saturday 19 December 2026, 14:20:00 local time. Factory "Studio" on Wi-Fi "Harbour Labs 5G", multicast 239.42.0.7:5310.
Workflow example — Invoice export starts with a CSV implementation, followed by the download tests and a permissions review in parallel. The static lines show job dependencies. Dragging a card changes its position only.
Computers (ring order, clockwise from the top):
  Ada's MacBook Pro  – this computer · macOS 15 · claude 2.1.4 · 2 slots, 1 busy · CPU 69% · local
  Kofi's ThinkPad    – Ubuntu 24.04 · claude 2.1.4 · 1 slot, busy · CPU 86% · 3 ms
  Mira's Mac mini    – macOS 15 · claude 2.1.3 · 2 slots, 1 busy · CPU 62% · 4 ms
  Sami's Windows PC  – Windows 11 · paused · CPU 14% · 11 ms
  Lena's MacBook Air – macOS 14 · offline, last seen 2 h ago
Jobs: Running – Add rate limiting to /api/payments (Ada, high, 4:12), Implement CSV invoice export endpoint (Kofi, 12:47),
  Review PR #214: currency rounding (Mira, queued by Kofi, 2:05). Queued – Fix flaky test LedgerSyncTests.Retry (attempt 2 of 3),
  Design dark mode for the settings screen (needs os:macos), Upgrade Angular to v21 in ledger-web (needs tool:node),
  Spec: export the audit log to S3 (low). Blocked – Acceptance tests for CSV invoice export, Review CSV invoice export.
  Done – Design CSV invoice export (13:58), Write spec for CSV invoice export (13:41), Review PR #209: webhook retries
  (failed, exit code 1, 12:15), Implement password reset emails (cancelled by Ada, 11:30), Spec: team invitations (10:02).
-->

- **Today:** Sat 19 Dec 2026, 14:20. **Factory:** Studio on Harbour Labs 5G (`239.42.0.7:5310`). **Repositories:** `harbourlabs/ledger-api` and `harbourlabs/ledger-web`.
- **Computers:** Ada's MacBook Pro (this computer), Kofi's ThinkPad, Mira's Mac mini, Sami's Windows PC (paused), Lena's MacBook Air (offline).
- **Story:** the CSV invoice export pipeline is half done. Spec and Design succeeded on Mira's Mac mini, Implement is running on Kofi's ThinkPad (queued from Ada's), and its acceptance tests and review are blocked behind it.

## Screens

| Kind | Screen | What it covers |
|---|---|---|
| Page | `factory` | Header (lockup, factory and Wi-Fi, sync pill, Settings, theme toggle, New job); the Computers panel (network ring and table), the Jobs panel (status tabs with counts, search, kind filter, job rows with a 4-step status track) and the Activity feed. States follow Magic Patterns: `default` (MP "live"), `loading`, `empty`, `no-results`, `error`, `alone` (no peer has answered yet), `isolated` (no network), plus `long` and `edge` stress states. `clients` (MP clients "many") shows each client's icon and name before the repository and the **Sent by** filter; `sender-no-results` reads "Nothing from Invoice bot right now." (L2-063). |
| Page | `welcome` | Before the computer is in a factory: Create a factory, Join with a code, and Factories on this network. |
| Page | `job` | The job's own page at `/jobs/<id>` (MP Job Detail): the **Jobs** link back, kind, status, short id, title, Cancel job or Retry, the status track, then the facts (**Sent by** first: "Invoice bot · command line", "Support dashboard · web app" or "Tutti app on …"), Prompt and History beside the boxed output from 992 px. Replaces the job detail drawer (issue 099). |
| Drawer | `node-settings` | This computer: name, accepting, slots, kinds, labels, agent priority (reordered in busy and failed), check, model and timeout; the factory: members, masked join code, Rotate secret, Leave factory. |
| Dialog | `new-job`, `cancel-job`, `create-factory`, `join-factory`, `accept-jobs`, `leave-factory` | Queuing a job, confirming a cancel, factory membership, and the owner's consent before accepting jobs (L2-049). |
| Toast | `job-toast` | Started, succeeded, deduplicated, failed, cancelled, queued (`with-action`), three stacked, and a queued retry (`retried`, [retried.html](notifications/job-toast/retried.html)). |
| Banner | `mesh-banner` | Looking for peers, back in sync, clock skew, secret rotated, secret changed, incompatible peer. |

## Open questions and assumptions

1. **States beyond Magic Patterns.** `long` (11 computers, Done tab with Show more, L2-036 AC3), `edge` (long and right-to-left names, 8 slots, a 4-hour run, an incompatible peer, L2-039 AC3), `welcome/empty`, and `job/busy` (Retry pressed) are extrapolated in the Magic Patterns style; Magic Patterns has no frame for them.
2. **Ring with more than five computers.** Magic Patterns draws five seats. With more computers the ring spaces them evenly and drops the labels; the table names them.
3. **Phone job rows.** L2-055 AC1 says rows show kind, title and time under 576 px; Magic Patterns keeps the status track on a second line. The mocks follow Magic Patterns; the spec may need a line on it.
4. **Spec-driven tweaks on Magic Patterns.** Under 576 px New job becomes an icon button and the status tabs scroll sideways (L2-055 AC1); the CPU column hides under 768 px (L2-055 AC5; Magic Patterns hides it under 640 px); a running computer's job title links to its detail (L2-039 AC2).
5. **Agent CLI.** The mocks show `claude`. The specs only say the agent CLI is configurable (L2-028).
6. **History on the job's page.** Magic Patterns' Job Detail screen has no History; L2-053 asks for it, so it sits under the Prompt in the facts column, in the page's section style. The Output schema section (103) sits under the output, as in Magic Patterns; it says "The client still gets it, marked as not matching." where Magic Patterns says "It was still sent to the client", because L2-066 keeps the output in the result rather than sending it. The Callback section arrives with issue 111. The **Key** fact (105) shows only on `job/sent-twice`; the other client mocks leave it out to stay short, although every job sent with a key shows it.
7. **No computer can take a job (106).** `job/no-computer` follows Magic Patterns' Job Detail `no-computer`: the warning with its first sentence in bold, each missing capability in mono, and **Computer** "None can take it" in the warning colour. Its message is L2-069's sentence, "None has tool:xcode. It stays queued until a computer with tool:xcode joins Studio, or you cancel it.", where Magic Patterns' sample names the Macs that came close; naming them is out of scope for 106. The **Key** fact shows the client's key, as on `job/sent-twice`. `job/unrunnable`, the app's own job, now shows the same L2-069 warning in place of L2-022's earlier "No online computer can run this job". On the board, a job no computer can take reads "No computer can take this job" in the warning colour, as Magic Patterns' `JobRow` does for a stuck job.
8. **Signed callbacks and retries (111, 112).** Every job page has Magic Patterns' Job Detail **Callback** section between the output and the Output schema, as `tutti-callback-status`. A client job with a callback shows `POST <url>`, **Not sent yet** and "Sent when the job finishes." while it runs (`job/default`, `job/sent-twice`), and **Sent** with the attempt's time, "200 OK in <n> ms" and "1 of 5" once delivered (`job/succeeded`, `job/cancelled`, `job/schema-mismatch`). `job/callback-retrying` reads **Retrying** with a clock and "Invoice bot hasn't confirmed yet. Attempt 3 of 5 in 40 s."; `job/callback-failed` reads **Failed** after 5 tries with **Send callback again**, which the computer that took the job offers; `job/callback-sending` is that button busy, with **Sending…** beside the heading; `job/callback-resent` says "Callback sent. Invoice bot confirmed it at 14:20:03." and lists the new attempt. On the Jobs page (`factory/clients`), nightly-build's jobs follow the note with "callback retrying" in the warning colour and "callback failed" in Signal ink. A client job without a callback reads "<client> didn't ask for a callback." (`job/no-computer`, `job/web-app`), and the app's own jobs read "Jobs queued in the Tutti app have no callback." Intended differences from Magic Patterns: the addresses are on this computer or the home network (`invoices.local`, `ci.local`, `localhost`), because L2-073 refuses the public addresses its sample data uses; the try made with **Send callback again** has no count, where Magic Patterns reads "6 of 5"; and the app's History also lists each callback attempt ("Callback failed · 502 Bad Gateway"), which the mocks leave out.
9. **Network section (115).** `settings-network` follows Magic Patterns' Settings Network screen for the Address and Who can connect parts, in all its states (`default`, `loading`, `empty`, `error`, `busy`, `saved`), plus `off`, the state a new install starts in. The Copy button keeps its visible label "Copy" and is named "Copy address". The Clients mocks gain the Network link.
10. **Certificate and Trust the certificate (116).** `settings-network` adds Magic Patterns' Certificate and Trust the certificate parts, with the tab states `trust-ios`, `trust-computers`, `trust-node` and `trust-python`, and `no-certificate` for a computer without Tutti's certificate authority, which Magic Patterns doesn't show. The specs differ from the design in four places. The Name row and the steps use the authority's own name, as devices show it ("Tutti Local CA (ada)"), not "Tutti local CA". The device steps give the download address, `http://<name>.local/tutti-ca.crt`. The commands call `/api/jobs`, not `/v1/jobs`. The Node tab's command fetches `/api/jobs` itself rather than running a `send-job.js` the reader doesn't have. With home network access off, the device lead adds "Turn on Home network first, so the device can download the certificate." Each device's text on Computers sits in one paragraph so it wraps as prose.
11. **Allowed web origins (117).** The `client` drawer follows Magic Patterns' Clients `client` overlay: **Allowed web origins** under **Name**, with the hint, the origins as an Entry list with a remove button each, and **Add origin**. `invalid-origin` is Magic Patterns' `invalid` for a bad origin, and `no-origins` a command-line client's empty list. Where Magic Patterns shows the help and the error together, the mocks show the error in place of the help, as every form field in the app does.
12. **Join code.** Shown as dash-separated groups. The exact length depends on how the secret and checksum are encoded.

<!-- coverage:start -->

Legend: ✅ mock exists · ➖ not applicable (reason in manifest) · ❌ missing

### Pages

| Screen | default | loading | empty | error | clients | sender-no-results | no-results | alone | isolated | long | edge | list | new | manual | connecting | invalid | busy | checking | downloadable | downloading | fallback | running | finished | failed | templates | template | saving | save-error | delete-template | delete-error | loop | loop-local | loop-checking | loop-invalid | loops | loop-active | loop-stopped | loop-error | off | saved | trust-ios | trust-computers | trust-node | trust-python | no-certificate | web-app | from-app | sent-twice | succeeded | job-failed | schema-mismatch | callback-failed | callback-retrying | callback-sending | callback-resent | cancelled | cancelling | unrunnable | no-computer | not-found | Requirements |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Factory (`factory`) | [✅](pages/factory/default.html) | [✅](pages/factory/loading.html) | [✅](pages/factory/empty.html) | [✅](pages/factory/error.html) | [✅](pages/factory/clients.html) | [✅](pages/factory/sender-no-results.html) | [✅](pages/factory/no-results.html) | [✅](pages/factory/alone.html) | [✅](pages/factory/isolated.html) | [✅](pages/factory/long.html) | [✅](pages/factory/edge.html) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | `L2-008`, `L2-009`, `L2-010`, `L2-022`, `L2-033`, `L2-034`, `L2-036`, `L2-039`, `L2-055`, `L2-056`, `L2-063`, `L2-066`, `L2-067`, `L2-068`, `L2-069`, `L2-074` |
| Workflows (`workflows`) | [✅](pages/workflows/default.html) | [✅](pages/workflows/loading.html) | [✅](pages/workflows/empty.html) | [✅](pages/workflows/error.html) |  |  |  |  |  |  |  | [✅](pages/workflows/list.html) | [✅](pages/workflows/new.html) | [✅](pages/workflows/manual.html) | [✅](pages/workflows/connecting.html) | [✅](pages/workflows/invalid.html) | [✅](pages/workflows/busy.html) | [✅](pages/workflows/checking.html) | [✅](pages/workflows/downloadable.html) | [✅](pages/workflows/downloading.html) | [✅](pages/workflows/fallback.html) | [✅](pages/workflows/running.html) | [✅](pages/workflows/finished.html) | [✅](pages/workflows/failed.html) | [✅](pages/workflows/templates.html) | [✅](pages/workflows/template.html) | [✅](pages/workflows/saving.html) | [✅](pages/workflows/save-error.html) | [✅](pages/workflows/delete-template.html) | [✅](pages/workflows/delete-error.html) | [✅](pages/workflows/loop.html) | [✅](pages/workflows/loop-local.html) | [✅](pages/workflows/loop-checking.html) | [✅](pages/workflows/loop-invalid.html) | [✅](pages/workflows/loops.html) | [✅](pages/workflows/loop-active.html) | [✅](pages/workflows/loop-stopped.html) | [✅](pages/workflows/loop-error.html) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | `L2-090`, `L2-091`, `L2-092`, `L2-055`, `L2-056` |
| Welcome (`welcome`) | [✅](pages/welcome/default.html) | ➖ | [✅](pages/welcome/empty.html) | ➖ |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | `L2-035`, `L2-055`, `L2-056` |
| Settings · Clients (`settings-clients`) | [✅](pages/settings-clients/default.html) | [✅](pages/settings-clients/loading.html) | [✅](pages/settings-clients/empty.html) | [✅](pages/settings-clients/error.html) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | `L2-059`, `L2-061`, `L2-055`, `L2-056` |
| Settings · Network (`settings-network`) | [✅](pages/settings-network/default.html) | [✅](pages/settings-network/loading.html) | [✅](pages/settings-network/empty.html) | [✅](pages/settings-network/error.html) |  |  |  |  |  |  |  |  |  |  |  |  | [✅](pages/settings-network/busy.html) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | [✅](pages/settings-network/off.html) | [✅](pages/settings-network/saved.html) | [✅](pages/settings-network/trust-ios.html) | [✅](pages/settings-network/trust-computers.html) | [✅](pages/settings-network/trust-node.html) | [✅](pages/settings-network/trust-python.html) | [✅](pages/settings-network/no-certificate.html) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | `L2-076`, `L2-077`, `L2-059`, `L2-055`, `L2-056` |
| Job (`job`) | [✅](pages/job/default.html) | [✅](pages/job/loading.html) | [✅](pages/job/empty.html) | [✅](pages/job/error.html) |  |  |  |  |  |  |  |  |  |  |  |  | [✅](pages/job/busy.html) |  |  |  |  |  |  | [✅](pages/job/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  | [✅](pages/job/web-app.html) | [✅](pages/job/from-app.html) | [✅](pages/job/sent-twice.html) | [✅](pages/job/succeeded.html) | [✅](pages/job/job-failed.html) | [✅](pages/job/schema-mismatch.html) | [✅](pages/job/callback-failed.html) | [✅](pages/job/callback-retrying.html) | [✅](pages/job/callback-sending.html) | [✅](pages/job/callback-resent.html) | [✅](pages/job/cancelled.html) | [✅](pages/job/cancelling.html) | [✅](pages/job/unrunnable.html) | [✅](pages/job/no-computer.html) | [✅](pages/job/not-found.html) | `L2-038`, `L2-063`, `L2-027`, `L2-030`, `L2-053`, `L2-055`, `L2-056`, `L2-066`, `L2-067`, `L2-068`, `L2-069`, `L2-073`, `L2-074` |

### Dialogs

| Screen | default | busy | invalid | failed | automatic | setup | downloading | generating | fallback | checking | manual | expanded | copied | invalid-origin | no-origins | revoked | Requirements |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Create a factory (`create-factory`) | [✅](dialogs/create-factory/default.html) | [✅](dialogs/create-factory/busy.html) | [✅](dialogs/create-factory/invalid.html) | [✅](dialogs/create-factory/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-004`, `L2-035` |
| Join a factory (`join-factory`) | [✅](dialogs/join-factory/default.html) | [✅](dialogs/join-factory/busy.html) | [✅](dialogs/join-factory/invalid.html) | [✅](dialogs/join-factory/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-005`, `L2-035` |
| New job (`new-job`) | [✅](dialogs/new-job/default.html) | [✅](dialogs/new-job/busy.html) | [✅](dialogs/new-job/invalid.html) | [✅](dialogs/new-job/failed.html) | [✅](dialogs/new-job/automatic.html) | [✅](dialogs/new-job/setup.html) | [✅](dialogs/new-job/downloading.html) | [✅](dialogs/new-job/generating.html) | [✅](dialogs/new-job/fallback.html) | [✅](dialogs/new-job/checking.html) | [✅](dialogs/new-job/manual.html) | [✅](dialogs/new-job/expanded.html) |  |  |  |  | `L2-020`, `L2-021`, `L2-022`, `L2-032`, `L2-037` |
| Settings (`node-settings`) | [✅](dialogs/node-settings/default.html) | [✅](dialogs/node-settings/busy.html) | [✅](dialogs/node-settings/invalid.html) | [✅](dialogs/node-settings/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-024`, `L2-028`, `L2-040` |
| Cancel job (`cancel-job`) | [✅](dialogs/cancel-job/default.html) | [✅](dialogs/cancel-job/busy.html) | ➖ | [✅](dialogs/cancel-job/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-027`, `L2-038` |
| Leave factory (`leave-factory`) | [✅](dialogs/leave-factory/default.html) | [✅](dialogs/leave-factory/busy.html) | ➖ | [✅](dialogs/leave-factory/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-006`, `L2-040` |
| Accept jobs (`accept-jobs`) | [✅](dialogs/accept-jobs/default.html) | [✅](dialogs/accept-jobs/busy.html) | ➖ |  |  |  |  |  |  |  |  |  |  |  |  |  | `L2-049` |
| New client (`new-client`) | [✅](dialogs/new-client/default.html) | [✅](dialogs/new-client/busy.html) | [✅](dialogs/new-client/invalid.html) | [✅](dialogs/new-client/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-059`, `L2-055`, `L2-056` |
| Client token (`client-token`) | [✅](dialogs/client-token/default.html) | ➖ | ➖ |  |  |  |  |  |  |  |  |  | [✅](dialogs/client-token/copied.html) |  |  |  | `L2-059`, `L2-055`, `L2-056` |
| Client (`client`) | [✅](dialogs/client/default.html) | [✅](dialogs/client/busy.html) | [✅](dialogs/client/invalid.html) | [✅](dialogs/client/failed.html) |  |  |  |  |  |  |  |  |  | [✅](dialogs/client/invalid-origin.html) | [✅](dialogs/client/no-origins.html) | [✅](dialogs/client/revoked.html) | `L2-061`, `L2-078`, `L2-059`, `L2-055`, `L2-056` |
| Revoke client (`revoke-client`) | [✅](dialogs/revoke-client/default.html) | [✅](dialogs/revoke-client/busy.html) | ➖ | [✅](dialogs/revoke-client/failed.html) |  |  |  |  |  |  |  |  |  |  |  |  | `L2-061`, `L2-059`, `L2-055`, `L2-056` |

### Notifications

| Screen | started | succeeded | deduplicated | failed | cancelled | with-action | stacked | retried | looking | back-in-sync | clock-skew | secret-rotated | secret-changed | incompatible | saved | revoked | Requirements |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Job toast (`job-toast`) | [✅](notifications/job-toast/started.html) | [✅](notifications/job-toast/succeeded.html) | [✅](notifications/job-toast/deduplicated.html) | [✅](notifications/job-toast/failed.html) | [✅](notifications/job-toast/cancelled.html) | [✅](notifications/job-toast/with-action.html) | [✅](notifications/job-toast/stacked.html) | [✅](notifications/job-toast/retried.html) |  |  |  |  |  |  |  |  | `L2-021`, `L2-027`, `L2-030`, `L2-034`, `L2-037` |
| Network banner (`mesh-banner`) |  |  |  |  |  |  |  |  | [✅](notifications/mesh-banner/looking.html) | [✅](notifications/mesh-banner/back-in-sync.html) | [✅](notifications/mesh-banner/clock-skew.html) | [✅](notifications/mesh-banner/secret-rotated.html) | [✅](notifications/mesh-banner/secret-changed.html) | [✅](notifications/mesh-banner/incompatible.html) |  |  | `L2-007`, `L2-009`, `L2-012`, `L2-013`, `L2-043`, `L2-044` |
| Client toast (`client-toast`) |  |  |  |  |  |  |  |  |  |  |  |  |  |  | [✅](notifications/client-toast/saved.html) | [✅](notifications/client-toast/revoked.html) | `L2-061`, `L2-059`, `L2-055`, `L2-056` |

<!-- coverage:end -->

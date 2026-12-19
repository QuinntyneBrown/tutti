# Tutti mocks

Static HTML mocks for the Tutti MVP: **one page** (the factory page at `/`) plus the dialogs, drawers, toasts and banners that open on it. Each state is a separate file. Every mock links the design system's [`tokens.css`](../design-system/tokens/tokens.css) and [`components.css`](../design-system/assets/components.css), plus `assets/mock.css` for the mock chrome. See [the design system](../design-system/index.html).

The logo lockup, mark, wordmark and palette come from the Magic Patterns file **Tutti Peer Network Branding** (frame "Logo Sheet"). They are redrawn here as inline SVG that follows the theme. The mark is five equal nodes on one shared ring, and the i-dot is the same node.

## How to open

- Open `index.html` from disk. It is the gallery of every screen and state.
- Add `?theme=dark` or `?theme=light` to any mock to force a theme. You can also press `t` or use the mock bar.
- Add `?chrome=0` to hide the mock bar and the notes; the page then looks exactly like the product.
- Re-check coverage and hygiene: `python .claude/skills/writing-html-mocks/scripts/check_mocks.py docs/mocks --write`
- Re-render screenshots (360, 768 and 1280 px, light and dark): `python .claude/skills/writing-html-mocks/scripts/screenshot_mocks.py docs/mocks`. The output goes to `docs/mocks/.cache/`; don't commit it.

## Brand tokens

| Role | Value | Token |
|---|---|---|
| Signal (logo nodes, i-dot) | `#E8432A` | `--palette-signal-500`, `--color-brand` |
| Accent for buttons and links, light theme | `#C9341D` (5.3:1 with white) | `--palette-signal-600` |
| Accent, dark theme | `#F08A75` (7.9:1 on Night) | `--palette-signal-300` |
| Ink (ring and letters, body text) | `#16151A` | `--palette-gray-900` |
| Paper (light canvas) | `#F6F3EE` | `--palette-gray-50` |
| Night (dark canvas) | `#0E0D12` | `--palette-gray-950` |
| Stone (secondary text) | `#6F6A62` (4.9:1 on Paper) | `--palette-gray-500` |
| Type | Inter, falling back to the system UI font | `--font-family-sans` |

The logo's `#E8432A` is only 4.0:1 against white, so it stays on the logo. Buttons and links use the darker `#C9341D` to pass WCAG AA.

## Cast and catalog

<!--
Today: Saturday 19 December 2026, 14:20 local time.
Factory: "Studio". Repositories: harbourlabs/ledger-api, harbourlabs/ledger-web.
Computers (nodes):
  Ada's MacBook Pro   – this computer · macOS 15 · claude 2.1.4 · 2 slots, 1 busy · accepting
  Kofi's ThinkPad     – Ubuntu 24.04 · claude 2.1.4 · 1 slot, busy
  Mira's Mac mini     – macOS 15 · claude 2.1.3 · 2 slots, 1 busy
  Sami's Windows PC   – Windows 11 · claude 2.1.4 · 1 slot · paused (not accepting)
  Lena's MacBook Air  – macOS 14 · offline, last seen 2 h ago (edge: incompatible Tutti 2.0)
Pipeline "CSV invoice export": Spec (succeeded 13:41, Mira) → Design (succeeded 13:58, Mira)
  → Implement (running on Kofi, 12:47 elapsed) → Test (blocked) → Review (blocked)
Other jobs: Add rate limiting to /api/payments (running here, high priority), Review PR #214 (running, Mira),
  Fix flaky test LedgerSyncTests.Retry (queued, attempt 2 of 3), Design dark mode for the settings screen,
  Upgrade Angular to v21 in ledger-web, Spec: export the audit log to S3 (queued, low),
  Review PR #209: webhook retries (failed, exit 1), Implement password reset emails (cancelled),
  Spec: team invitations (succeeded).
-->

- **Today:** Sat 19 Dec 2026, 14:20. **Factory:** Studio. **Repositories:** `harbourlabs/ledger-api` and `harbourlabs/ledger-web`.
- **Computers:**
  - Ada's MacBook Pro (this computer)
  - Kofi's ThinkPad
  - Mira's Mac mini
  - Sami's Windows PC (paused)
  - Lena's MacBook Air (offline)
- **Story:** the CSV invoice export pipeline is half done. The Spec and Design stages succeeded, Implement is running on Kofi's ThinkPad, and Test and Review are blocked behind it.

## Screens

| Kind | Screen | What it covers |
|---|---|---|
| Page | `factory` | The single MVP page. It has the computers strip and the job board (Blocked, Queued, Running, Done) with search and filters by kind. Its `welcome` state is the first run, before the computer is in a factory. Its `offline` state is the computer on its own, with no Wi-Fi. |
| Drawer | `job-detail` | Status, dependencies, live agent output, result, Cancel and Retry. |
| Drawer | `node-settings` | This computer's name, whether it accepts jobs, slots, job kinds, labels, agent check, join code, rotating the secret, and leaving the factory. |
| Dialog | `new-job`, `cancel-job`, `create-factory`, `join-factory`, `accept-jobs`, `leave-factory` | Queuing a job, confirming a cancel, factory membership, and the owner's consent before accepting jobs (L2-049). |
| Toast | `job-toast` | Job started, succeeded, deduplicated, failed, cancelled, and three toasts stacked. |
| Banner | `mesh-banner` | Looking for peers, back in sync, clock skew, secret rotated, incompatible peer. |

## Open questions and assumptions

1. **One page.** Your brief says the MVP is a single page, so the separate routes in L2-036 to L2-040 (`/jobs`, `/jobs/:id`, `/peers`, `/settings`, `/welcome`) are folded into it. Job detail and settings are drawers, the peers list is a strip of cards, and welcome is a state of the page. L2-035 to L2-040 need updating to match.
2. **Theme toggle.** The specs say the theme follows the OS (L2-056). There is no toggle in the product UI; the toggle in the mock bar is for review only.
3. **Agent CLI.** The mocks show `claude`. The specs only say the agent CLI is configurable (L2-028).
4. **Join code.** It is shown as dash-separated Crockford base32 groups. The exact length depends on how the secret and checksum are encoded.
5. **Inter.** The mocks name Inter but don't load it, so mocks opened from disk fall back to the system font.

<!-- coverage:start -->

Legend: ✅ mock exists · ➖ not applicable (reason in manifest) · ❌ missing

### Pages

| Screen | default | loading | empty | error | no-results | welcome | offline | long | edge | Requirements |
|---|---|---|---|---|---|---|---|---|---|---|
| Factory (`factory`) | [✅](pages/factory/default.html) | [✅](pages/factory/loading.html) | [✅](pages/factory/empty.html) | [✅](pages/factory/error.html) | [✅](pages/factory/no-results.html) | [✅](pages/factory/welcome.html) | [✅](pages/factory/offline.html) | [✅](pages/factory/long.html) | [✅](pages/factory/edge.html) | `L2-008`, `L2-009`, `L2-022`, `L2-033`, `L2-034`, `L2-036`, `L2-039`, `L2-055`, `L2-056` |

### Dialogs

| Screen | default | busy | invalid | failed | succeeded | job-failed | cancelling | Requirements |
|---|---|---|---|---|---|---|---|---|
| New job (`new-job`) | [✅](dialogs/new-job/default.html) | [✅](dialogs/new-job/busy.html) | [✅](dialogs/new-job/invalid.html) | [✅](dialogs/new-job/failed.html) |  |  |  | `L2-020`, `L2-021`, `L2-022`, `L2-032`, `L2-037` |
| Job detail (`job-detail`, also [not-found](dialogs/job-detail/not-found.html)) | [✅](dialogs/job-detail/default.html) | [✅](dialogs/job-detail/busy.html) | ➖ | [✅](dialogs/job-detail/failed.html) | [✅](dialogs/job-detail/succeeded.html) | [✅](dialogs/job-detail/job-failed.html) | [✅](dialogs/job-detail/cancelling.html) | `L2-027`, `L2-030`, `L2-038`, `L2-053` |
| Cancel job (`cancel-job`) | [✅](dialogs/cancel-job/default.html) | [✅](dialogs/cancel-job/busy.html) | ➖ | [✅](dialogs/cancel-job/failed.html) |  |  |  | `L2-027` |
| Create a factory (`create-factory`) | [✅](dialogs/create-factory/default.html) | [✅](dialogs/create-factory/busy.html) | [✅](dialogs/create-factory/invalid.html) | [✅](dialogs/create-factory/failed.html) |  |  |  | `L2-004`, `L2-035` |
| Join a factory (`join-factory`) | [✅](dialogs/join-factory/default.html) | [✅](dialogs/join-factory/busy.html) | [✅](dialogs/join-factory/invalid.html) | [✅](dialogs/join-factory/failed.html) |  |  |  | `L2-005`, `L2-035` |
| Settings (`node-settings`) | [✅](dialogs/node-settings/default.html) | [✅](dialogs/node-settings/busy.html) | [✅](dialogs/node-settings/invalid.html) | [✅](dialogs/node-settings/failed.html) |  |  |  | `L2-024`, `L2-028`, `L2-040` |
| Accept jobs (`accept-jobs`) | [✅](dialogs/accept-jobs/default.html) | [✅](dialogs/accept-jobs/busy.html) | ➖ |  |  |  |  | `L2-049` |
| Leave factory (`leave-factory`) | [✅](dialogs/leave-factory/default.html) | [✅](dialogs/leave-factory/busy.html) | ➖ | [✅](dialogs/leave-factory/failed.html) |  |  |  | `L2-006`, `L2-040` |

### Notifications

| Screen | info | success | warning | danger | with-action | stacked | persistent | Requirements |
|---|---|---|---|---|---|---|---|---|
| Job toast (`job-toast`) | [✅](notifications/job-toast/info.html) | [✅](notifications/job-toast/success.html) | [✅](notifications/job-toast/warning.html) | [✅](notifications/job-toast/danger.html) | [✅](notifications/job-toast/with-action.html) | [✅](notifications/job-toast/stacked.html) |  | `L2-021`, `L2-027`, `L2-030`, `L2-034` |
| Network banner (`mesh-banner`) | [✅](notifications/mesh-banner/info.html) | [✅](notifications/mesh-banner/success.html) | [✅](notifications/mesh-banner/warning.html) | [✅](notifications/mesh-banner/danger.html) |  |  | [✅](notifications/mesh-banner/persistent.html) | `L2-007`, `L2-009`, `L2-012`, `L2-013`, `L2-043`, `L2-044` |

<!-- coverage:end -->

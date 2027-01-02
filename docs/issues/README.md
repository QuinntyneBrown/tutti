# Tutti issues

Tutti tracks implementation work as numbered Markdown files in this folder. The
Issues Viewer (`tools/issues-viewer/`) indexes them, computes slice completion,
and renders each issue with the design documents it links to.

## Browsing the issues

| Mode | Command | URL |
| --- | --- | --- |
| Standalone | `npm run issues` | `http://127.0.0.1:4321` |
| Permanent host (macOS) | `./scripts/deploy` | `https://issues.<hostname>` |
| Local folder | open `tools/issues-viewer/index.html` from disk | `file://…` |

See [hosting on macOS](../hosting-macos.md) for the permanent host.

## File conventions

- **File name** — `NNN-short-slug.md`, numbered from `001` without gaps. The
  number is the issue's identity; never reuse one.
- **Title** — the first `# ` heading, written `# NNN — Title`.
- **Meta line** — the first line that contains `**Status:**`, fields separated
  by `·`:

  ```markdown
  **Status:** Open · **Type:** Slice · **Journey:** J01 · **Effort:** 2 days
  ```

  | Field | Values | Effect in the viewer |
  | --- | --- | --- |
  | `Status` | `Open`, `Completed` (also `Done`, `Closed`) | status filter and slice completion |
  | `Type` | `Slice`, `Epic` | an epic tracks other issues; it is excluded from slice metrics and hidden by **Hide epics** |
  | `Journey` | a code from [journeys](../journeys.md), or `n/a` | journey badge |
  | `OS` | Optional Node platform (`win32`, `darwin`, `linux`) | Limits automated newest-issue selection to that OS. Omit for any OS. |
  | `Effort` | a number of days | effort totals |

- **Checklist** — `- [ ]` and `- [x]` items are counted per issue.
- **Links** — link specs and designs with relative paths, for example
  `[L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host)`.
  The viewer opens any `.md` file inside `docs/` in place.

`README.md` is shown as an overview. `TEMPLATE.md` is never listed; copy it to
start a new issue.

## Implementation plan

Open slices are worked in parallel streams; see [STREAMS.md](STREAMS.md) for who works what, in which order, and how to claim a slice.

Tutti is planned as 12 epics and 66 slices, 196 effort days in all. Each slice is
a thin vertical increment of no more than 4 days that follows the
[definition of done](../definition-of-done.md). Every slice names its
dependencies, so slices without a dependency between them can run in parallel.
Each slice links the requirements in [docs/specs](../specs/L2.md) that it
implements; step 1 of each slice sets their status.

Work the epics in this order:

1. **Walking skeleton** — [003](003-epic-node-foundation.md): build, test and serve a node on one computer.
2. **Useful on one computer** — [009](009-epic-single-node-jobs.md) and [019](019-epic-factory-page.md): queue and run agent jobs locally, watched on a live board.
3. **A factory of computers** — [028](028-epic-mesh-protocol.md), [037](037-epic-factory-membership.md) and [043](043-epic-distributed-scheduling.md): the encrypted mesh, joining, replication and claiming.
4. **Control and pipelines** — [053](053-epic-lifecycle-and-recovery.md), [058](058-epic-pipelines.md) and [061](061-epic-live-output.md).
5. **Hardening and release** — [064](064-epic-network-resilience.md), [070](070-epic-node-service.md) and [075](075-epic-quality-and-observability.md).
6. **Client programs** — [093](093-epic-client-programs.md): any outside program, a command-line tool or a web app on a phone, tablet or computer, runs jobs with a client token. Work [094](094-epic-client-tokens.md) and [100](100-epic-client-jobs-api.md) first, then [107](107-epic-live-updates.md), [113](113-epic-home-network.md) and [118](118-epic-tutti-command.md) in parallel, then [124](124-epic-client-api-docs.md).

| Epic | Effort (days) |
| --- | --- |
| [003 — Node foundation (walking skeleton)](003-epic-node-foundation.md) | 14 |
| [009 — Jobs on a single node](009-epic-single-node-jobs.md) | 26 |
| [019 — Factory page and real-time UI](019-epic-factory-page.md) | 25 |
| [028 — Mesh protocol](028-epic-mesh-protocol.md) | 23 |
| [037 — Factory membership](037-epic-factory-membership.md) | 16 |
| [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md) | 31 |
| [053 — Job control and recovery](053-epic-lifecycle-and-recovery.md) | 10.5 |
| [058 — Pipelines](058-epic-pipelines.md) | 6 |
| [061 — Live job output](061-epic-live-output.md) | 6.5 |
| [064 — Network resilience](064-epic-network-resilience.md) | 12 |
| [070 — Node service and installation](070-epic-node-service.md) | 11 |
| [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md) | 15 |

Client programs, planned on 2026-12-20 under the parent epic [093](093-epic-client-programs.md), add 6 epics and 30 slices, 68.5 effort days. Their screens are designed in Magic Patterns (see [093](093-epic-client-programs.md#designs)):

| Epic | Effort (days) |
| --- | --- |
| [094 — Client tokens](094-epic-client-tokens.md) | 13.5 |
| [100 — Client jobs API](100-epic-client-jobs-api.md) | 13 |
| [107 — Live updates for clients](107-epic-live-updates.md) | 13 |
| [113 — Client programs on the home network](113-epic-home-network.md) | 12 |
| [118 — The tutti command](118-epic-tutti-command.md) | 8 |
| [124 — Client API docs and examples](124-epic-client-api-docs.md) | 9 |

## Index

| # | Issue | Type | Status |
| --- | --- | --- | --- |
| 001 | [Issues Viewer](001-issues-viewer.md) | Slice | Completed |
| 002 | [Verify the permanent issues host on macOS](002-verify-issues-host-on-macos.md) | Slice | Completed |
| 003 | [Epic: Node foundation (walking skeleton)](003-epic-node-foundation.md) | Epic | Completed |
| 004 | [Scaffold the node solution and test harness](004-scaffold-node-solution.md) | Slice | Completed |
| 005 | [Serve the UI and API on loopback](005-local-web-host.md) | Slice | Completed |
| 006 | [Local durable storage and node identity](006-local-storage-and-identity.md) | Slice | Completed |
| 007 | [Protect the local API](007-protect-local-api.md) | Slice | Completed |
| 008 | [Test seams and the simulated network](008-test-seams-and-simulated-network.md) | Slice | Completed |
| 009 | [Epic: Jobs on a single node](009-epic-single-node-jobs.md) | Epic | Completed |
| 010 | [Ledger events and deterministic job state](010-ledger-events-and-job-state.md) | Slice | Completed |
| 011 | [Submit a job through the API](011-submit-a-job.md) | Slice | Completed |
| 012 | [Query jobs and job history](012-query-jobs.md) | Slice | Completed |
| 013 | [Deduplicate active jobs on one node](013-deduplicate-active-jobs.md) | Slice | Completed |
| 014 | [Agent profiles and CLI probe](014-agent-profiles-and-probe.md) | Slice | Completed |
| 015 | [Isolated job workspace and repository checkout](015-isolated-job-workspace.md) | Slice | Completed |
| 016 | [Run the agent with a local worker](016-local-worker-runs-agent.md) | Slice | Completed |
| 017 | [Redact credentials from output and logs](017-redact-credentials.md) | Slice | Completed |
| 018 | [Push the job branch](018-push-job-branch.md) | Slice | Completed |
| 019 | [Epic: Factory page and real-time UI](019-epic-factory-page.md) | Epic | Completed |
| 020 | [Angular shell, tokens and theming](020-angular-shell-and-tokens.md) | Slice | Completed |
| 021 | [Real-time event stream](021-realtime-event-stream.md) | Slice | Completed |
| 022 | [Client real-time service and stores](022-client-realtime-service.md) | Slice | Completed |
| 023 | [Job board](023-job-board.md) | Slice | Completed |
| 024 | [Done-column paging and board virtualization](024-board-paging-and-virtualization.md) | Slice | Completed |
| 025 | [New job dialog](025-new-job-dialog.md) | Slice | Completed |
| 026 | [Job detail drawer](026-job-detail-drawer.md) | Slice | Completed |
| 027 | [Job toasts](027-job-toasts.md) | Slice | Completed |
| 028 | [Epic: Mesh protocol](028-epic-mesh-protocol.md) | Epic | Completed |
| 029 | [Message envelope and AEAD encryption](029-message-envelope-and-encryption.md) | Slice | Completed |
| 030 | [Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md) | Slice | Completed |
| 031 | [UDP multicast transport and interface selection](031-udp-transport-and-interfaces.md) | Slice | Completed |
| 032 | [Presence announcements and peer liveness](032-presence-and-liveness.md) | Slice | Completed |
| 033 | [Protocol versioning and incompatible peers](033-protocol-versioning.md) | Slice | Completed |
| 034 | [Reliable directed messages](034-reliable-directed-messages.md) | Slice | Completed |
| 035 | [Chunked payload transfer](035-chunked-transfers.md) | Slice | Completed |
| 036 | [Peer input hardening](036-peer-input-hardening.md) | Slice | Completed |
| 037 | [Epic: Factory membership](037-epic-factory-membership.md) | Epic | Completed |
| 038 | [Create a factory and keep its secret safe](038-create-factory.md) | Slice | Completed |
| 039 | [Join codes and joining a factory](039-join-codes-and-joining.md) | Slice | Completed |
| 040 | [Welcome state with create and join dialogs](040-welcome-create-and-join.md) | Slice | Completed |
| 041 | [Leave a factory](041-leave-factory.md) | Slice | Completed |
| 042 | [Rotate the factory secret](042-rotate-factory-secret.md) | Slice | Completed |
| 043 | [Epic: Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md) | Epic | Completed |
| 044 | [Replicate ledger events over the mesh](044-replicate-ledger-events.md) | Slice | Completed |
| 045 | [Anti-entropy reconciliation](045-anti-entropy.md) | Slice | Completed |
| 046 | [Supersede concurrent duplicate jobs](046-supersede-concurrent-duplicates.md) | Slice | Completed |
| 047 | [Node settings API and capabilities](047-node-settings-and-capabilities.md) | Slice | Completed |
| 048 | [Owner consent to accept jobs](048-owner-consent.md) | Slice | Completed |
| 049 | [Capability matching and eligibility](049-capability-matching.md) | Slice | Completed |
| 050 | [Claim protocol](050-claim-protocol.md) | Slice | Completed |
| 051 | [Computers strip](051-computers-strip.md) | Slice | Completed |
| 052 | [Node settings drawer](052-node-settings-drawer.md) | Slice | Completed |
| 053 | [Epic: Job control and recovery](053-epic-lifecycle-and-recovery.md) | Epic | Completed |
| 054 | [Cancel jobs across the factory](054-cancel-jobs.md) | Slice | Completed |
| 055 | [Retry failed and cancelled jobs](055-retry-jobs.md) | Slice | Completed |
| 056 | [Lease, heartbeat and requeue](056-lease-and-heartbeat.md) | Slice | Completed |
| 057 | [Recover interrupted jobs at start-up](057-startup-recovery.md) | Slice | Completed |
| 058 | [Epic: Pipelines](058-epic-pipelines.md) | Epic | Completed |
| 059 | [Job dependencies](059-job-dependencies.md) | Slice | Completed |
| 060 | [Dependency results downstream and the dependency picker](060-pipeline-context-and-picker.md) | Slice | Completed |
| 061 | [Epic: Live job output](061-epic-live-output.md) | Epic | Completed |
| 062 | [Output log and local output stream](062-output-log-and-local-stream.md) | Slice | Completed |
| 063 | [Stream output from remote computers](063-remote-output-stream.md) | Slice | Completed |
| 064 | [Epic: Network resilience](064-epic-network-resilience.md) | Epic | Completed |
| 065 | [Partition tolerance and claim conflicts](065-partition-tolerance.md) | Slice | Completed |
| 066 | [Interface changes, sleep and wake](066-interface-changes-and-sleep.md) | Slice | Completed |
| 067 | [Mesh banners and the offline state](067-mesh-banners.md) | Slice | Completed |
| 068 | [Convergence under packet loss](068-packet-loss-convergence.md) | Slice | Completed |
| 069 | [Ledger retention and compaction](069-ledger-retention.md) | Slice | Completed |
| 070 | [Epic: Node service and installation](070-epic-node-service.md) | Epic | Completed |
| 071 | [Service lifecycle: single instance and graceful stop](071-service-lifecycle.md) | Slice | Completed |
| 072 | [macOS LaunchAgent install](072-macos-launch-agent.md) | Slice | Completed |
| 073 | [Linux systemd user unit](073-linux-systemd-user-unit.md) | Slice | Completed |
| 074 | [Windows per-user logon task](074-windows-logon-task.md) | Slice | Completed |
| 075 | [Epic: Observability, performance and accessibility](075-epic-quality-and-observability.md) | Epic | Completed |
| 076 | [Structured logs and job audit](076-structured-logs-and-audit.md) | Slice | Completed |
| 077 | [Health and metrics](077-health-and-metrics.md) | Slice | Completed |
| 078 | [Latency and idle resource benchmarks](078-latency-and-idle-benchmarks.md) | Slice | Completed |
| 079 | [Responsive layouts](079-responsive-layouts.md) | Slice | Completed |
| 080 | [Accessibility audit](080-accessibility-audit.md) | Slice | Completed |
| 081 | [Frontend Angular workspace with an app and a component library](081-frontend-angular-workspace.md) | Slice | Completed |
| 082 | [Move the .NET code into a backend folder](082-backend-folder.md) | Slice | Completed |
| 083 | [Align specs, mocks, design system and UI code with the Magic Patterns design](083-align-with-magic-patterns.md) | Slice | Completed |
| 084 | [Steady the ledger replication acceptance tests](084-flaky-ledger-replication-tests.md) | Slice | Completed |
| 085 | [Final visual parity pass against Magic Patterns](085-ui-parity-pass.md) | Slice | Completed |
| 086 | [Remaining visual differences from Magic Patterns](086-remaining-ui-parity-differences.md) | Slice | Completed |
| 087 | [Remaining to-dos at wrap-up](087-wrap-up-todos.md) | Slice | Completed |
| 088 | [Install Tutti on this Mac at https://tutti.local](088-local-install-tutti-local.md) | Slice | Completed |
| 089 | [New job does nothing in a tab opened before a redeploy](089-new-job-dead-after-redeploy.md) | Slice | Completed |
| 090 | [Accept jobs and Save fail in a tab opened before the node restarted](090-settings-fail-after-node-restart.md) | Slice | Completed |
| 091 | [Stuck "already in a factory" after a restart](091-stuck-in-factory-after-restart.md) | Slice | Completed |
| 092 | [Windows Firewall hides the other computers](092-windows-firewall-blocks-peers.md) | Slice | Completed |
| 093 | [Epic: Client programs run jobs on Tutti](093-epic-client-programs.md) | Epic | Completed |
| 094 | [Epic: Client tokens](094-epic-client-tokens.md) | Epic | Completed |
| 095 | [Create and name client tokens in Settings](095-create-client-tokens.md) | Slice | Completed |
| 096 | [Sign in with a client token](096-sign-in-with-a-client-token.md) | Slice | Completed |
| 097 | [Rename and revoke client tokens](097-rename-and-revoke-client-tokens.md) | Slice | Completed |
| 098 | [Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md) | Slice | Completed |
| 099 | [The Jobs page and the job's page show each job's client](099-jobs-page-shows-client.md) | Slice | Completed |
| 100 | [Epic: Client jobs API](100-epic-client-jobs-api.md) | Epic | Completed |
| 101 | [Give a job a time limit](101-job-time-limit.md) | Slice | Completed |
| 102 | [Choose a job's output format and read its output](102-output-format-and-read-output.md) | Slice | Completed |
| 103 | [Check JSON output against a schema before finishing](103-json-output-schema.md) | Slice | Completed |
| 104 | [Clients cancel their own jobs](104-clients-cancel-own-jobs.md) | Slice | Completed |
| 105 | [One idempotency key, one job](105-one-key-one-job.md) | Slice | Completed |
| 106 | [Say plainly when no computer can take a job](106-no-computer-can-take-job.md) | Slice | Completed |
| 107 | [Epic: Live updates for clients](107-epic-live-updates.md) | Epic | Completed |
| 108 | [Follow a job on a live event stream](108-job-event-stream.md) | Slice | Completed |
| 109 | [Live output on the job's event stream](109-live-output-on-stream.md) | Slice | Completed |
| 110 | [Resume a dropped stream without missing events](110-resume-dropped-stream.md) | Slice | Completed |
| 111 | [Signed callbacks when a job finishes, fails or is cancelled](111-signed-callbacks.md) | Slice | Completed |
| 112 | [Retry callbacks until the client answers](112-retry-callbacks.md) | Slice | Completed |
| 113 | [Epic: Client programs on the home network](113-epic-home-network.md) | Epic | Completed |
| 114 | [A certificate for the Mac's network name](114-certificate-for-network-name.md) | Slice | Completed |
| 115 | [Accept client calls from the home network, and refuse the internet](115-home-network-access.md) | Slice | Completed |
| 116 | [Show the owner how to trust the certificate on each device](116-trust-certificate-on-devices.md) | Slice | Completed |
| 117 | [Allow each web app's origin, set per client token (CORS)](117-cors-per-client-token.md) | Slice | Completed |
| 118 | [Epic: The tutti command](118-epic-tutti-command.md) | Epic | Completed |
| 119 | [tutti submit and tutti jobs](119-tutti-submit-and-jobs.md) | Slice | Completed |
| 120 | [tutti wait prints the job's output](120-tutti-wait.md) | Slice | Completed |
| 121 | [tutti cancel](121-tutti-cancel.md) | Slice | Completed |
| 122 | [The tutti certificate file option](122-tutti-cacert-option.md) | Slice | Completed |
| 123 | [tutti follow](123-tutti-follow.md) | Slice | Completed |
| 124 | [Epic: Client API docs and examples](124-epic-client-api-docs.md) | Epic | Completed |
| 125 | [Client API reference and OpenAPI document](125-client-api-reference.md) | Slice | Completed |
| 126 | [curl examples](126-curl-examples.md) | Slice | Completed |
| 127 | [Node.js examples](127-node-examples.md) | Slice | Completed |
| 128 | [Python examples](128-python-examples.md) | Slice | Completed |
| 129 | [Web app example for a phone, tablet or computer](129-web-app-example.md) | Slice | Completed |
| 130 | [Steady the reliable-message and supersede acceptance tests](130-flaky-messaging-and-supersede-tests.md) | Slice | Completed |
| 131 | [Serve the Issues Viewer at issues.tutti.local from the installed gateway](131-issues-host-on-installed-gateway.md) | Slice | Completed |
| 132 | [Support Codex CLI alongside Claude Code](132-codex-agent.md) | Slice | Completed |
| 133 | [Support Google Antigravity and GitHub Copilot CLI](133-agy-copilot.md) | Slice | Completed |
| 134 | [Refresh and complete the Tutti journey films](134-journey-films.md) | Epic | Completed |
| 135 | [Film J13 · See the factory's computers](135-film-j13.md) | Slice | Completed |
| 136 | [Film J02 · Create a factory](136-film-j02.md) | Slice | Completed |
| 137 | [Film J03 · Join a factory](137-film-j03.md) | Slice | Completed |
| 138 | [Film J04 · Leave a factory or rotate its secret](138-film-j04.md) | Slice | Completed |
| 139 | [Film J05 · Configure this computer](139-film-j05.md) | Slice | Completed |
| 140 | [Film J06 · Consent to accept jobs](140-film-j06.md) | Slice | Completed |
| 141 | [Film J08 · Run a job on a free computer](141-film-j08.md) | Slice | Completed |
| 142 | [Film J01 · Track implementation progress](142-film-j01.md) | Slice | Completed |
| 143 | [Film J07 · Submit a job](143-film-j07.md) | Slice | Completed |
| 144 | [Film J09 · Watch the job board live](144-film-j09.md) | Slice | Completed |
| 145 | [Film J10 · Follow a job's live output](145-film-j10.md) | Slice | Completed |
| 146 | [Film J11 · Cancel or retry a job](146-film-j11.md) | Slice | Completed |
| 147 | [Film J12 · Run a multi-stage pipeline](147-film-j12.md) | Slice | Completed |
| 148 | [Film J14 · Recover interrupted jobs](148-film-j14.md) | Slice | Completed |
| 149 | [Film J15 · Stay in sync through network drops](149-film-j15.md) | Slice | Completed |
| 150 | [Film J16 · Install the node service](150-film-j16.md) | Slice | Completed |
| 151 | [Film J17 · Diagnose the factory](151-film-j17.md) | Slice | Completed |
| 152 | [Film J18 · Connect a client program](152-film-j18.md) | Slice | Completed |
| 153 | [Film J19 · Run jobs from a client program](153-film-j19.md) | Slice | Completed |
| 154 | [Film J20 · Follow a client's job live](154-film-j20.md) | Slice | Completed |
| 155 | [Film J21 · Use Tutti from a phone, tablet or another computer](155-film-j21.md) | Slice | Completed |
| 156 | [Film J22 · Run jobs with the tutti command](156-film-j22.md) | Slice | Completed |
| 157 | [Film J23 · Build a client from the docs](157-film-j23.md) | Slice | Completed |
| 159 | [Prioritize Codex and let owners reorder agents](159-agent-priority.md) | Slice | Completed |
| 160 | [Make manual job titles optional](160-automatic-job-titles.md) | Slice | Completed |
| 161 | [Collapse optional job fields and move manual titles to Settings](161-simplify-new-job.md) | Slice | Completed |
| 162 | [Remove redundant captions across Tutti](162-concise-interface-copy.md) | Slice | Completed |
| 163 | [Infer job kind from the prompt](163-automatic-job-kind.md) | Slice | Completed |
| 164 | [Workflows](164-epic-workflows.md) | Epic | Completed |
| 165 | [Build and run a visual workflow](165-visual-workflows.md) | Slice | Completed |
| 166 | [Save and reuse workflow templates](166-workflow-templates.md) | Slice | Completed |
| 167 | [Repeat work on a natural-language interval](167-workflow-loops.md) | Slice | Completed |
| 168 | [Create jobs from a task list](168-workflow-generated-jobs.md) | Slice | Completed |
| 169 | [Parameterize workflow templates and jobs](169-workflow-parameters.md) | Slice | Completed |
| 170 | [Save the Software Development workflow template](170-software-development-template.md) | Slice | Completed |
| 171 | [Edit long workflow parameters with Gemini Nano](171-workflow-text-editor.md) | Slice | Completed |
| 172 | [Rerun Software Development for Twirl & Learn](172-rerun-twirl-learn.md) | Slice | Completed |
| 173 | [Report incomplete workflow jobs as failures](173-workflow-failures.md) | Slice | Completed |
| 174 | [Default Software Development to public kebab-case repositories](174-repository-defaults.md) | Slice | Completed |
| 175 | [Require /engineering-requirements in Software Development](175-workflow-requirements-skill.md) | Slice | Completed |
| 176 | [Extract the design system after HTML mocks](176-workflow-design-system.md) | Slice | Completed |
| 177 | [Create and run Family Day Planning](177-family-day-planning.md) | Slice | Completed |
| 178 | [Check Family Day Planning for missing outings](178-family-day-coverage.md) | Slice | Completed |
| 179 | [Store and download job artifacts](179-job-artifacts.md) | Slice | Completed |
| 180 | [Keep long job results and prompts within the page](180-wrap-job-results-and-prompts.md) | Slice | Completed |
| 181 | [Upload and download workflows](181-workflow-files.md) | Slice | Completed |
| 182 | [Schedule jobs and workflows](182-scheduled-work.md) | Epic | Completed |
| 183 | [Schedule one-time and recurring work through the owner API](183-schedule-api.md) | Slice | Completed |
| 184 | [Schedule work from Jobs and Workflows](184-schedule-controls.md) | Slice | Completed |
| 185 | [Preserve job retries when restarting with live streams](185-restart-with-live-streams.md) | Slice | Completed |
| 186 | [Discover peers when multicast works in one direction](186-reciprocal-presence.md) | Bug | Completed |
| 187 | [Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md) | Epic | Completed |
| 188 | [Explain why a computer cannot take work](188-factory-diagnostics.md) | Slice | Completed |
| 189 | [Diagnose one-way discovery and blocked replies](189-mesh-path-check.md) | Slice | Completed |
| 190 | [Restore discovery after Wi-Fi changes](190-mesh-recovery.md) | Slice | Completed |
| 191 | [Resume stalled ledger transfers](191-sync-recovery.md) | Slice | Completed |
| 192 | [Find native Codex under the Tutti service account](192-codex-discovery.md) | Slice | Completed |
| 193 | [Detect expired agent sign-in before claiming work](193-agent-readiness.md) | Slice | Completed |
| 194 | [Enforce Codex-only execution across workflows](194-codex-only-workflows.md) | Slice | Completed |
| 195 | [Check workflow readiness before dispatch](195-workflow-preflight.md) | Slice | Completed |
| 196 | [Guide owners through verified repairs](196-recovery-console.md) | Slice | Completed |
| 197 | [Export a redacted troubleshooting timeline](197-recovery-audit.md) | Slice | Completed |
| 198 | [Verify real work across three computers](198-three-node-canary.md) | Slice | Completed |
| 199 | [Require evidence before reporting a verification job passed](199-verification-evidence.md) | Slice | Completed |
| 200 | [Track paused workers during one-way discovery](200-paused-direct-worker.md) | Slice | Completed |
| 201 | [Investigate intermittent remote artifact acceptance failure](201-remote-artifact-intermittent.md) | Bug | Completed |
| 202 | [Show one header on Troubleshoot](202-diagnostics-header.md) | Bug | Completed |
| 203 | [Run a dependency graph from several epics](203-parallel-issue-workflows.md) | Slice | Completed |
| 204 | [Review generated changes and retry rejected work](204-reviewed-issue-workflows.md) | Slice | Completed |
| 205 | [Deliver large Codex prompts across a mixed-version factory](205-large-codex-prompts.md) | Slice | Completed |
| 206 | [Run Software Development for Tutti Dispatch](206-tutti-dispatch.md) | Slice | Completed |
| 207 | [Keep Windows jobs running without crash dialogs](207-windows-worker-crash-dialogs.md) | Slice | Completed |
| 208 | [Isolate Windows tests from the installed worker](208-windows-test-isolation.md) | Slice | Completed |
| 209 | [Preserve multiline editor layout in Windows builds](209-windows-monaco-build.md) | Slice | Completed |
| 210 | [Publish tested GitHub commits throughout Software Development](210-software-development-checkpoints.md) | Slice | Completed |
| 211 | [Verify the RIMLIGHT Parallel Epics run](211-rimlight-verification.md) | Slice | Closed |
| 212 | [Bring Cupola’s missing Angular components into Tutti’s library and design system](212-epic-cupola-components.md) | Epic | Completed |
| 213 | [Add numeric entry alongside existing Tutti form controls](213-cupola-numeric-field.md) | Slice | Completed |
| 214 | [Add suggestions, local date and time, files and destination selection](214-cupola-field-types.md) | Slice | Completed |
| 215 | [Add range sliders and palette swatches to the Tutti design system and library](215-cupola-visual-controls.md) | Slice | Completed |
| 216 | [Navigate an object tree and resize its pane](216-cupola-tree.md) | Slice | Completed |
| 217 | [Compose a resizable Tutti workspace and status strip](217-cupola-shell.md) | Slice | Completed |
| 218 | [Browse folders and preview selected objects](218-cupola-browse.md) | Slice | Completed |
| 219 | [Search objects and annotations from the workspace](219-cupola-search.md) | Slice | Completed |
| 220 | [Display live and fixed time with clocks and timers](220-cupola-time.md) | Slice | Completed |
| 221 | [Inspect and annotate selected items in Tutti panels](221-cupola-inspectors.md) | Slice | Completed |
| 222 | [Inspect streaming rows and configure table columns](222-cupola-table.md) | Slice | Completed |
| 223 | [Show latest values in tables and flowing columns](223-cupola-latest.md) | Slice | Completed |
| 224 | [Explore live plots with legends and a shared cursor](224-cupola-plots.md) | Slice | Completed |
| 225 | [Configure bar, scatter and series displays](225-cupola-charts.md) | Slice | Completed |
| 226 | [Add configurable dial and meter gauges](226-cupola-gauges.md) | Slice | Completed |
| 227 | [Compose conditions, filters and summary widgets](227-cupola-conditions.md) | Slice | Completed |
| 228 | [Arrange embedded views on a dashboard canvas](228-cupola-canvas.md) | Slice | Completed |
| 229 | [Compose flexible panes, tabs and safe linked views](229-cupola-layouts.md) | Slice | Completed |
| 230 | [Explore image history with annotations and orientation](230-cupola-imagery.md) | Slice | Completed |
| 231 | [Coordinate event tracks on a shared timeline](231-cupola-timeline.md) | Slice | Completed |
| 232 | [Review activities in plans, Gantt charts and time lists](232-cupola-plans.md) | Slice | Completed |
| 233 | [Capture notes and inspect embedded snapshots](233-cupola-notebook.md) | Slice | Completed |
| 234 | [Inspect faults and monitor operational indicators](234-cupola-operations.md) | Slice | Completed |
| 235 | [Let workers commit and push GitHub checkpoints](235-worker-git-access.md) | Slice | Completed |
| 236 | [Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md) | Epic | Completed |
| 237 | [Define bidirectional CCSDS packets over UDP](237-ccsds-udp.md) | Slice | Completed |
| 238 | [Publish every state message at 20 Hz](238-cyclic-publisher.md) | Slice | Completed |
| 239 | [Report node health, resources and connected networks](239-node-metrics.md) | Slice | Completed |
| 240 | [Report current work, timing and results](240-job-metrics.md) | Slice | Completed |
| 241 | [Emit one event per failure occurrence](241-failure-events.md) | Slice | Completed |
| 242 | [Accept one command and reject concurrent requests](242-command-slot.md) | Slice | Completed |
| 243 | [Expose node operations as telecommands](243-node-commands.md) | Slice | Completed |
| 244 | [Document telemetry and commands in two simple tables](244-message-tables.md) | Slice | Completed |
| 245 | [Respect Windows Git credentials for publication](245-windows-git-credentials.md) | Slice | Completed |
| 246 | [Protect active jobs and preserve interrupted checkouts](246-protect-interrupted-work.md) | Slice | Completed |
| 247 | [Fail jobs that report a blocker](247-blocked-job-output.md) | Slice | Completed |
| 248 | [Tutti recovery plan](248-tutti-recovery-plan.md) | Operations | Completed |
| 249 | [Serve https://tutti.local on Windows and Linux installs](249-local-https-windows-linux.md) | Slice | Completed |
| 250 | [Exchange node packets with the generated Station package](250-station-package.md) | Slice | Completed |
| 251 | [Publish telemetry and listen for commands by default](251-default-local-telemetry.md) | Slice | Completed |
| 252 | [Skip two intermittent acceptance tests during integration runs](252-integration-test-skips.md) | Slice | Completed |
| 253 | [Run one fifth of tests before each push in under two minutes on lower-powered machines](253-test-runtime-and-count.md) | Slice | Completed |
| 254 | [Show active workers when peer announcements go quiet](254-worker-heartbeat-presence.md) | Slice | Completed |
| 255 | [Limit publication jobs to five minutes](255-bounded-checkpoints.md) | Slice | Completed |
| 261 | [Preserve successful completion across delayed heartbeats](261-delayed-heartbeats.md) | Slice | Completed |
| 262 | [Rejoin once after rapid Wi-Fi changes](262-rapid-wifi-rejoin.md) | Slice | Completed |
| 263 | [Make automatic lease expiry optional and disabled by default](263-optional-lease-expiry.md) | Slice | Completed |
| 264 | [Retry after a lost acknowledgement and intervening traffic](264-interleaved-retry.md) | Slice | Completed |
| 265 | [Drop a disconnected pinned adapter](265-disconnected-adapter.md) | Slice | Completed |
| 266 | [Handle duplicate and out-of-order transfer chunks](266-duplicate-transfer-chunks.md) | Slice | Completed |
| 267 | [Restore peer eligibility when clock skew clears](267-clock-skew-recovery.md) | Slice | Completed |
| 268 | [Share the create-tutti-jobs skill](268-create-tutti-jobs-skill.md) | Slice | Completed |
| 269 | [Choose steps for a template run](269-template-steps.md) | Slice | Completed |
| 270 | [Create a follow-up from job detail](270-job-follow-up.md) | Slice | Completed |
| 271 | [Require relevant skills throughout Software Development](271-workflow-skills.md) | Slice | Completed |
| 272 | [Suggest GitHub repositories by owner](272-repository-suggestions.md) | Slice | Completed |
| 273 | [Pause a workflow for owner action](273-workflow-pause.md) | Slice | Completed |
| 274 | [Send Tutti-branded HTML email](274-branded-email.md) | Slice | Completed |
| 275 | [Guide workflow runs with a configurable wizard](275-workflow-wizard.md) | Slice | Completed |
| 276 | [Film J24 · The handoff](276-film-j24.md) | Slice | Completed |
| 277 | [Run jobs and workflows on this computer only](277-local-only.md) | Slice | Completed |
| 278 | [Prioritize agy and verify a local Desktop workflow](278-agy-local-workflow.md) | Slice | Completed |
| 279 | [Save Hill Climb on My Judgment in local Tutti](279-hill-climb-template.md) | Slice | Completed |
| 280 | [Add workflows or jobs to workflows and templates](280-nested-workflows.md) | Slice | Completed |
| 281 | [Keep a free loopback address for the Windows gateway](281-gateway-bind-address.md) | Slice | Completed |
| 282 | [Let Antigravity workers publish Git commits](282-agy-git-publication.md) | Slice | Completed |
| 283 | [Filter jobs by failure and computer, and remove Troubleshoot from Computers](283-job-board-filters.md) | Slice | Completed |
| 284 | [Make agent run timeout configurable in Settings and off by default](284-configurable-agent-timeout.md) | Slice | Completed |
| 285 | [Always launch agents with full permissions](285-always-unrestricted-agent-launch.md) | Slice | Completed |
| 286 | [Make Claude the default agent on this computer](286-claude-default-agent.md) | Slice | Completed |
| 287 | [Filter failed jobs by time window and by this or other computers](287-failed-time-window-and-computer-groups.md) | Slice | Completed |
| 288 | [Notifications disappear after 5 seconds](288-toasts-disappear-after-5-seconds.md) | Slice | Completed |
| 289 | [Install Tutti as an app and use it full screen](289-installable-pwa-full-screen.md) | Slice | Completed |
| 290 | [Drag the dividers between the factory page panels](290-draggable-factory-dividers.md) | Slice | Completed |
| 291 | [Epic: Run long workflows unattended](291-epic-unattended-workflows.md) | Epic | Open |
| 292 | [Measure how long workflows run without the owner](292-unattended-run-score.md) | Slice | Completed |
| 293 | [Retry failed agent attempts automatically](293-retry-failed-attempts.md) | Slice | Completed |
| 294 | [Wait out agent usage limits and switch agents](294-usage-limits-and-failover.md) | Slice | Completed |
| 295 | [Read structured progress from each agent](295-structured-agent-events.md) | Slice | Completed |
| 296 | [Detect and restart stalled agents](296-detect-stalled-agents.md) | Slice | Completed |
| 297 | [Continue an interrupted attempt where it stopped](297-resume-interrupted-attempts.md) | Slice | Completed |
| 298 | [Resume a failed workflow from the step that failed](298-resume-failed-run.md) | Slice | Completed |
| 299 | [Choose what happens when a step fails](299-step-failure-policy.md) | Slice | Completed |
| 300 | [Release review holds automatically within limits](300-bounded-auto-review.md) | Slice | Completed |
| 301 | [Integrate accepted changes automatically](301-integrate-accepted-changes.md) | Slice | Completed |
| 302 | [Finish running jobs before an upgrade restarts the node](302-drain-before-upgrade.md) | Slice | Completed |
| 303 | [Keep the computer awake while work remains](303-keep-computer-awake.md) | Slice | Completed |
| 304 | [Tell the owner when a run finishes or needs help](304-run-notifications.md) | Slice | Completed |
| 305 | [Set time and usage budgets for a run](305-run-budgets.md) | Slice | Completed |
| 306 | [Keep heartbeats cheap on day-long jobs](306-constant-cost-heartbeats.md) | Slice | Completed |
| 307 | [Prove a 24-hour unattended run](307-unattended-soak-test.md) | Slice | Open |
| 308 | [Let Parallel Epics plan the issues in this repository](308-plan-this-repository.md) | Slice | Completed |
| 309 | [Epic: Run business app journeys as workflows](309-epic-business-app-workflows.md) | Epic | Completed |
| 310 | [Start a saved workflow from a client program or the command line](310-start-workflow-from-client.md) | Slice | Completed |
| 311 | [Approve, send back or answer at a workflow pause](311-decide-at-a-pause.md) | Slice | Completed |
| 312 | [Give a step the files published by earlier steps](312-pass-files-between-steps.md) | Slice | Completed |
| 313 | [Let a job use a chosen folder on its computer](313-local-folders-for-jobs.md) | Slice | Completed |
| 314 | [Give chosen jobs a named sign-in](314-named-sign-ins-for-jobs.md) | Slice | Completed |
| 315 | [Connect tool servers to chosen jobs](315-tool-servers-for-jobs.md) | Slice | Completed |
| 316 | [Share workflows for the 21 photographer journeys](316-studio-journey-templates.md) | Slice | Completed |
| 317 | [Warn before an agent's sign-in expires](317-warn-before-sign-in-expires.md) | Slice | Completed |
| 318 | [Maximize the workflow graph to full screen](318-maximize-workflow-graph.md) | Slice | Completed |
| 319 | [Explore clearer designs for the Workflows page](319-explore-workflows-page-designs.md) | Slice | Completed |
| 320 | [Epic: Make the Workflows page easy to use](320-epic-clearer-workflows-page.md) | Epic | Completed |
| 321 | [Find workflows and runs in tabs and tables](321-workflows-tabs-and-tables.md) | Slice | Completed |
| 322 | [Say how long a run took, how far it is and why it stopped](322-workflow-run-facts.md) | Slice | Completed |
| 323 | [Open the Workflows page on what needs you](323-workflows-overview.md) | Slice | Completed |
| 324 | [Epic: Tablet mode](324-epic-tablet-mode.md) | Epic | Completed |
| 325 | [Open Tutti in tablet mode](325-tablet-mode-now.md) | Slice | Completed |
| 326 | [Follow, cancel and retry jobs in tablet mode](326-tablet-jobs.md) | Slice | Completed |
| 327 | [Start a job by voice or touch](327-tablet-new-job.md) | Slice | Completed |
| 328 | [Answer and start workflows in tablet mode](328-tablet-workflows.md) | Slice | Completed |
| 329 | [Set up tablet mode for a treadmill or bike](329-tablet-setup.md) | Slice | Completed |
| 330 | [Read Tutti from across the room](330-tablet-across-the-room.md) | Slice | Completed |
| 331 | [Pair a tablet](331-pair-a-tablet.md) | Slice | Completed |
| 332 | [Epic: Keep code lean with cleanup runs](332-epic-code-cleanup.md) | Epic | Open |
| 333 | [Fail a review job that changed the code](333-review-jobs-change-nothing.md) | Slice | Completed |
| 334 | [Let a command decide whether a step passed](334-command-checks.md) | Slice | Completed |
| 335 | [Send a message to a running job](335-message-a-running-job.md) | Slice | Completed |
| 336 | [Repeat a schedule every month](336-monthly-schedules.md) | Slice | Completed |
| 337 | [Share a workflow that removes outdated code](337-code-cleanup-workflow.md) | Slice | Completed |
| 338 | [Improve a template from its runs](338-improve-template-from-run.md) | Slice | Completed |
| 339 | [Clean up Tutti with its own workflow](339-clean-up-tutti.md) | Slice | Open |
| 340 | [Keep Full screen in reach throughout tablet mode](340-tablet-full-screen.md) | Slice | Completed |
| 341 | [Return to desktop mode from any tablet page](341-tablet-desktop-mode.md) | Slice | Completed |
| 342 | [Keep tablet screen controls clear of notifications](342-tablet-notifications.md) | Slice | Completed |
| 343 | [Open a terminal from any tablet page](343-tablet-terminal.md) | Slice | Completed |
| 344 | [Show the target repository on the job page](344-job-target-repository.md) | Slice | Completed |
| 345 | [Remove job kinds and show target repositories on Jobs](345-job-repositories.md) | Slice | Completed |
| 346 | [Switch and advertise the default provider](346-switch-provider.md) | Slice | Completed |
| 347 | [Clear job history from Settings](347-clear-job-history.md) | Slice | Completed |
| 348 | [Epic: Model tiers for jobs and workflows](348-epic-model-tiers.md) | Epic | Completed |
| 349 | [Define model tiers and built-in provider defaults](349-model-tier-provider-defaults.md) | Slice | Completed |
| 350 | [Persist per-provider model tiers in Node Settings API](350-node-settings-model-tiers-api.md) | Slice | Completed |
| 351 | [Accept and store model tier on job drafts](351-job-draft-model-tier.md) | Slice | Completed |
| 352 | [Advertise supported model tiers and match eligible computers](352-model-tier-capabilities-and-eligibility.md) | Slice | Completed |
| 353 | [Launch and resume agents with the tier's resolved model](353-worker-resolve-model-tier.md) | Slice | Completed |
| 354 | [Support model tier on workflows, step cards and nested workflows](354-workflow-model-tier-planning.md) | Slice | Completed |
| 355 | [Preserve model tier across templates, files, schedules, tasks and recovery](355-workflow-model-tier-persistence.md) | Slice | Completed |
| 356 | [Pass --tier on tutti submit and document job modelTier](356-cli-submit-model-tier.md) | Slice | Completed |
| 357 | [Override model tier when starting a workflow via Client API and tutti start](357-client-and-cli-start-workflow-tier.md) | Slice | Completed |
| 358 | [Configure each provider's model tiers in Settings](358-settings-configure-provider-tiers.md) | Slice | Completed |
| 359 | [Select model tier in the New job dialog](359-new-job-dialog-model-tier.md) | Slice | Completed |
| 360 | [Show model tier and resolved model on the Job detail page](360-job-detail-model-tier.md) | Slice | Completed |
| 361 | [Select a workflow's default model tier in the Workflow editor](361-workflow-editor-default-tier.md) | Slice | Completed |
| 362 | [Override model tier per job card in the Workflow editor](362-workflow-card-tier-override.md) | Slice | Completed |
| 363 | [Select model tier in tablet New job](363-tablet-new-job-model-tier.md) | Slice | Completed |
| 364 | [Select model tier when starting a workflow in tablet mode](364-tablet-workflow-start-model-tier.md) | Slice | Completed |
| 365 | [Use valid CLI model slugs for Antigravity model tier defaults](365-agy-model-tier-cli-defaults.md) | Slice | Completed |
| 366 | [Epic: Create, run and schedule templated jobs](366-epic-templated-jobs.md) | Epic | Completed |
| 367 | [Save, edit, delete, run and exchange job templates via the owner API](367-job-templates-api.md) | Slice | Completed |
| 368 | [Schedule templated jobs through the owner API](368-schedule-templated-jobs-api.md) | Slice | Completed |
| 369 | [Author, run, schedule and wizard-configure templated jobs in New job](369-new-job-template-controls.md) | Slice | Completed |
| 370 | [Browse, open, upload, download and delete job templates from Jobs](370-job-templates-dialog.md) | Slice | Completed |
| 371 | [Start saved job templates from Client API, Settings and tutti CLI](371-client-and-cli-job-templates.md) | Slice | Completed |
| 372 | [Start saved job templates in tablet mode](372-tablet-job-templates.md) | Slice | Completed |
| 373 | [Full-page master-detail job editor](373-job-editor-page.md) | Slice | Completed |
| 374 | [Verify automatic provider fallback on the local node](374-automatic-provider-fallback.md) | Slice | Completed |
| 375 | [Remember provider limits and detect quota recovery](375-provider-quota-recovery.md) | Slice | Completed |
| 376 | [Watch origin/main and force local upgrades](376-watch-main.md) | Slice | Completed |
| 377 | [Install the global tutti tool and report watcher status](377-global-tool.md) | Slice | Completed |
| 378 | [Use a supported Codex Fast model and stop futile local retries](378-model-retry.md) | Bug | Completed |
| 379 | [Show watcher and update status in Settings](379-settings-updates.md) | Slice | Completed |
| 380 | [Save Improve Software Development](380-improve-software-development.md) | Slice | Completed |
| 381 | [Hot reload the UI without leaving full screen](381-full-screen-refresh.md) | Slice | Completed |
| 382 | [Correct Codex tier IDs and Claude Frontier](382-provider-model-ids.md) | Bug | Completed |
| 384 | [Stop automatic retries after an explicit Codex prompt refusal](384-prompt-refusal.md) | Slice | Completed |
| 385 | [Isolate simulated attempts from worker startup recovery](385-telemetry-startup.md) | Slice | Completed |
| 386 | [Filter Activity by computer](386-activity-computer.md) | Slice | Completed |
| 387 | [Reject invalid experiment limits before dispatch](387-workflow-integer-ranges.md) | Slice | Completed |
| 388 | [Default Jobs to this computer](388-local-jobs-default.md) | Slice | Completed |
| 389 | [Check job destinations before external changes](389-destination-preflight.md) | Slice | Completed |
| 390 | [Protect macOS job folder aliases in output and artifacts](390-folder-path-aliases.md) | Slice | Completed |
| 391 | [Remove speculative tier warnings](391-tier-warnings.md) | Slice | Completed |
| 392 | [Keep the Tutti header visible on desktop](392-sticky-header.md) | Slice | Completed |
| 393 | [Install the Software Development workflow template](393-install-software-development.md) | Slice | Completed |
| 394 | [First-class artifacts](394-epic-artifacts.md) | Epic | Completed |
| 395 | [Pass complete Family Day research files](395-family-day-files.md) | Slice | Completed |
| 396 | [Store and manage independent artifacts](396-artifact-storage.md) | Slice | Completed |
| 397 | [Stream and replicate large artifacts](397-artifact-replication.md) | Slice | Completed |
| 398 | [Resolve artifact URLs on any factory node](398-artifact-urls.md) | Slice | Completed |
| 399 | [Manage artifacts in the library](399-artifact-library.md) | Slice | Completed |
| 400 | [Expose artifact links to workflow consumers](400-workflow-artifact-links.md) | Slice | Completed |
| 403 | [Chain jobs and workflows](403-chain-jobs-and-workflows.md) | Slice | Completed |
| 404 | [Make ledger repair advance across interrupted batches](404-ledger-repair-progress.md) | Slice | Completed |
| 405 | [Prevent stale claims from bypassing retry delays](405-stale-retry-claims.md) | Slice | Completed |
| 406 | [Recover ready jobs that receive no claim](406-ready-job-claim.md) | Slice | Completed |
| 407 | [Exclude draining workers from queue availability](407-draining-worker-capacity.md) | Slice | Completed |
| 408 | [Reconcile pending cancellation when a worker reconnects](408-offline-cancellation.md) | Slice | Completed |
| 409 | [Separate dependency waits from dispatch and restart delays](409-dispatch-timing.md) | Slice | Completed |
| 410 | [Restore prompt dispatch across three computers](410-factory-coordination.md) | Epic | Open |
| 411 | [Locate and reduce delays between claim and agent start](411-workspace-start-delay.md) | Slice | Completed |
| 412 | [Verify job delivery when only direct announcements arrive](412-direct-only-delivery.md) | Slice | Completed |
| 413 | [Admit valid workflow file dependencies on peers](413-workflow-input-replication.md) | Slice | Completed |
| 414 | [Factory Gantt and capacity planning](414-factory-gantt.md) | Epic | Completed |
| 415 | [Inspect job history in a full-screen Gantt chart](415-gantt-history.md) | Slice | Completed |
| 416 | [Measure historical slot utilization](416-gantt-capacity.md) | Slice | Completed |
| 417 | [Estimate execution times](417-gantt-estimates.md) | Slice | Completed |
| 418 | [Forecast the job queue](418-gantt-queue.md) | Slice | Completed |
| 419 | [Project scheduled and nested workflows](419-gantt-workflows.md) | Slice | Completed |
| 420 | [Find and fill idle capacity](420-gantt-gaps.md) | Slice | Completed |
| 421 | [Release the Mac deployment lock after installation](421-deploy-lock-inheritance.md) | Slice | Completed |
| 422 | [Agent operations under unreliable connectivity](422-agent-operations.md) | Epic | Completed |
| 423 | [Direct reachability checks](423-direct-reachability.md) | Slice | Completed |
| 424 | [Agent planning and recovery](424-agent-planning.md) | Slice | Completed |
| 425 | [Preserve the Git cause when repository checkout fails](425-checkout-failure-cause.md) | Slice | Completed |
| 426 | [File Tutti issues for failed jobs](426-failure-issues.md) | Slice | Completed |
| 427 | [Publish workflow health report cards](427-workflow-report-cards.md) | Slice | Completed |
| 428 | [Restart workflows from report cards](428-report-card-restarts.md) | Slice | Completed |
| 429 | [Auto-commit and push filed issues to origin/main](429-auto-commit-and-push-issues.md) | Slice | Completed |
| 430 | [Keep Report Cards available across saved workflow upgrades](430-report-card-upgrade-compatibility.md) | Slice | Completed |
| 431 | [Run jobs and workflows locally, externally, or by default](431-execution-placement-locally-externally-default.md) | Slice | Completed |
| 432 | [Recover interrupted workflow steps](432-recover-workflow-steps.md) | Slice | Completed |
| 433 | [Report unexpected attempts before retry](433-report-unexpected-attempts.md) | Slice | Completed |
| 480 | [Require delivery of authorized work](480-authorized-delivery.md) | Slice | Completed |
| 481 | [Redesign workflow report cards](481-report-card-redesign.md) | Slice | Completed |
| 482 | [Keep long paths usable in Windows job checkouts](482-windows-workspace-git.md) | Slice | Completed |
| 485 | [Read workflow job prompts in full screen](485-prompt-reader.md) | Slice | Completed |
| 486 | [Continue useful work through recoverable failures](486-continue-recoverable-work.md) | Slice | Completed |
| 488 | [Allow Software Development checkouts in the job workspace](488-workspace-checkout.md) | Slice | Completed |
| 487 | [Choose a computer by name for jobs and workflows](487-named-computer.md) | Slice | Completed |
| 511 | [Use requested destinations directly](511-direct-destinations.md) | Slice | Completed |
| 512 | [Persist job criteria and repair tickets](512-job-evaluation.md) | Slice | Completed |
| 513 | [Evaluate and repair jobs until verified](513-ralph-loop.md) | Slice | Completed |
| 514 | [Record evidence and revise impossible criteria](514-scope-revisions.md) | Slice | Completed |
| 515 | [Evaluate workflows and recover dependencies](515-workflow-evaluation.md) | Slice | Completed |
| 516 | [Show Working and Done with evaluation evidence](516-run-progress.md) | Slice | Completed |
| 510 | [Universal evaluation and repair](510-universal-evaluation.md) | Epic | Completed |
| 517 | [Recover missing named folders](517-folder-recovery.md) | Slice | Completed |
| 518 | [Evaluate reported blockers after repair](518-evaluate-blockers.md) | Slice | Completed |
| 524 | [Guided agent onboarding](524-agent-onboarding.md) | Epic | Open |
| 525 | [Guide agent setup in Settings](525-agent-setup.md) | Slice | Completed |
| 526 | [Offer agent setup after creating or joining a factory](526-first-agent.md) | Slice | Open |
| 527 | [Tailor installation help to the worker operating system](527-agent-install-help.md) | Slice | Open |
| 528 | [Refresh agent checks on return](528-agent-refresh.md) | Slice | Open |
| 529 | [Guide the first job through completion](529-first-agent-job.md) | Slice | Open |
| 530 | [Link waiting jobs and workflows to setup](530-agent-repair-links.md) | Slice | Open |
| 531 | [Explain agent readiness across computers](531-peer-agent-readiness.md) | Slice | Open |
| 532 | [Diagnose agent installation compatibility](532-agent-compatibility.md) | Slice | Open |
| 534 | [Create agent instruction files in Software Development](534-agent-instruction-files.md) | Slice | Completed |
| 535 | [Require named skills, test rules and visual parity in Software Development](535-delivery-rules-and-parity.md) | Slice | Completed |
| 536 | [Research similar apps and improve the design over ten rounds](536-design-rounds.md) | Slice | Completed |
| 546 | [Stop leftover processes and leave locked folders behind](546-leftovers-and-locked-folders.md) | Slice | Completed |
| 547 | [Delete a job's folder whatever it holds](547-delete-any-workspace.md) | Slice | Completed |
| 548 | [Recover from an evaluator that hangs or fails](548-evaluator-recovery.md) | Slice | Completed |
| 549 | [Recognise a gap that repeats](549-repeated-gaps.md) | Slice | Completed |
| 550 | [Start every agent with long instructions](550-long-instructions.md) | Slice | Completed |
| 551 | [Pass on the end of a failure](551-failure-endings.md) | Slice | Completed |
| 552 | [Go on without a step that may be missing](552-continue-without-step.md) | Slice | Completed |
| 553 | [Recover past an event that can't be accepted](553-refused-events.md) | Slice | Completed |
| 554 | [Hold back a job that is interrupted again and again](554-repeated-interruptions.md) | Slice | Completed |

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

## Index

| # | Issue | Type | Status |
| --- | --- | --- | --- |
| 001 | [Issues Viewer](001-issues-viewer.md) | Slice | Completed |
| 002 | [Verify the permanent issues host on macOS](002-verify-issues-host-on-macos.md) | Slice | Open |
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
| 086 | [Remaining visual differences from Magic Patterns](086-remaining-ui-parity-differences.md) | Slice | Open |
| 087 | [Remaining to-dos at wrap-up](087-wrap-up-todos.md) | Slice | Open |
| 088 | [Install Tutti on this Mac at https://tutti.local](088-local-install-tutti-local.md) | Slice | Completed |
| 089 | [New job does nothing in a tab opened before a redeploy](089-new-job-dead-after-redeploy.md) | Slice | Completed |
| 090 | [Accept jobs and Save fail in a tab opened before the node restarted](090-settings-fail-after-node-restart.md) | Slice | Completed |
| 091 | [Stuck "already in a factory" after a restart](091-stuck-in-factory-after-restart.md) | Slice | Completed |
| 092 | [Windows Firewall hides the other computers](092-windows-firewall-blocks-peers.md) | Slice | Completed |
| 093 | [Marketing site](093-marketing-site.md) | Slice | Completed |

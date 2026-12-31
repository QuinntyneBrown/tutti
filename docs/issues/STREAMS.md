# Work streams

From the cut-over on 2026-12-19, the open slices are worked by two Claude sessions in parallel, each on its own machine, both pushing straight to `main`.

| Stream | Owner | Scope |
| --- | --- | --- |
| A | the second session | Mesh protocol, factory membership, replicated ledger and network resilience (backend) |
| B | the integrator session | Node settings, scheduling, job control, live output, service install, observability |
| C | the integrator session | UI slices on `@tutti/components` |
| D | a helper session (joined 2026-12-19) | Unblocking slices on the critical path, taken from any stream when unclaimed and ready; first 044, which 050 and all of stream B wait on |

The integrator also owns the shared files when they conflict: `docs/specs/L2.md` statuses, `docs/journeys.md`, `docs/issues/README.md`, and the hotspots `backend/src/Tutti.Node/Hosting/NodeApp.cs` and `backend/src/Tutti.Node/Seams/Seams.cs`. On a rebase conflict in any of them, keep both sides.

## How to pick and claim a slice

1. `git pull --rebase` on `main`.
2. Take the first slice in your stream whose Status is `Open` (not claimed) and whose dependencies are all `Completed`.
3. Claim it before working: change only its Status line to `**Status:** Open · **Claimed by:** stream X · ...` (keep the rest of the line), commit `NNN: claim`, push. If the push is rejected, pull and re-check; if the slice was claimed meanwhile, take the next one.
4. Finish it under the [definition of done](../definition-of-done.md), set its Status to `Completed`, run `npm test`, push.

## Stream A — mesh and distribution (critical path)

| Order | Slice | Depends on |
| --- | --- | --- |
| 1 | [029 — Message envelope and AEAD encryption](029-message-envelope-and-encryption.md) | 008 |
| 2 | [030 — Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md) | 029 |
| 3 | [031 — UDP multicast transport and interface selection](031-udp-transport-and-interfaces.md) | 029 |
| 4 | [032 — Presence announcements and peer liveness](032-presence-and-liveness.md) | 030 |
| 5 | [033 — Protocol versioning and incompatible peers](033-protocol-versioning.md) | 032 |
| 6 | [034 — Reliable directed messages](034-reliable-directed-messages.md) | 030 |
| 7 | [035 — Chunked payload transfer](035-chunked-transfers.md) | 034 |
| 8 | [036 — Peer input hardening](036-peer-input-hardening.md) | 035 |
| 9 | [038 — Create a factory and keep its secret safe](038-create-factory.md) | 029, 006 |
| 10 | [039 — Join codes and joining a factory](039-join-codes-and-joining.md) | 038, 032 |
| 11 | [041 — Leave a factory](041-leave-factory.md) | 039, 016 |
| 12 | [042 — Rotate the factory secret](042-rotate-factory-secret.md) | 039, 034 |
| 13 | [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md) | 032, 035, 011 |
| 14 | [045 — Anti-entropy reconciliation](045-anti-entropy.md) | 044 |
| 15 | [046 — Supersede concurrent duplicate jobs](046-supersede-concurrent-duplicates.md) | 044, 013 |
| 16 | [065 — Partition tolerance and claim conflicts](065-partition-tolerance.md) | 045, 056 |
| 17 | [066 — Interface changes, sleep and wake](066-interface-changes-and-sleep.md) | 031, 056 |
| 18 | [068 — Convergence under packet loss](068-packet-loss-convergence.md) | 065 |
| 19 | [069 — Ledger retention and compaction](069-ledger-retention.md) | 045 |
| 20 | [189 — Diagnose one-way discovery and blocked replies](189-mesh-path-check.md) | 188 |
| 21 | [190 — Restore discovery after Wi-Fi changes](190-mesh-recovery.md) | 189 |
| 22 | [191 — Resume stalled ledger transfers](191-sync-recovery.md) | 188 |
| 23 | [254 — Show active workers when peer announcements go quiet](254-worker-heartbeat-presence.md) | 032, 190 |
| 24 | [404 — Make ledger repair advance across interrupted batches](404-ledger-repair-progress.md) | 191, 260 |
| 25 | [412 — Verify job delivery when only direct announcements arrive](412-direct-only-delivery.md) | 409 |
| 26 | [413 — Admit valid workflow file dependencies on peers](413-workflow-input-replication.md) | 412 |
| 27 | [423 — Direct reachability checks](423-direct-reachability.md) | 412 |
| 28 | [424 — Agent planning and recovery](424-agent-planning.md) | 420, 423 |

## Stream B — node, scheduling, job control, service

| Order | Slice | Depends on |
| --- | --- | --- |
| 1 | [062 — Output log and local output stream](062-output-log-and-local-stream.md) | 016, 026, 017 |
| 2 | [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md) | 014, 032 |
| 3 | [048 — Owner consent to accept jobs](048-owner-consent.md) | 047, 023 |
| 4 | [049 — Capability matching and eligibility](049-capability-matching.md) | 047 |
| 5 | [050 — Claim protocol](050-claim-protocol.md) | 049, 016, 034, 044 |
| 6 | [054 — Cancel jobs across the factory](054-cancel-jobs.md) | 050, 026 |
| 7 | [055 — Retry failed and cancelled jobs](055-retry-jobs.md) | 054 |
| 8 | [056 — Lease, heartbeat and requeue](056-lease-and-heartbeat.md) | 050 |
| 9 | [057 — Recover interrupted jobs at start-up](057-startup-recovery.md) | 056 |
| 10 | [059 — Job dependencies](059-job-dependencies.md) | 044, 054 |
| 11 | [060 — Dependency results downstream and the dependency picker](060-pipeline-context-and-picker.md) | 059, 025 |
| 12 | [071 — Service lifecycle: single instance and graceful stop](071-service-lifecycle.md) | 056 |
| 13 | [072 — macOS LaunchAgent install](072-macos-launch-agent.md) | 071 |
| 14 | [073 — Linux systemd user unit](073-linux-systemd-user-unit.md) | 071 |
| 15 | [074 — Windows per-user logon task](074-windows-logon-task.md) | 071 |
| 16 | [076 — Structured logs and job audit](076-structured-logs-and-audit.md) | 050 |
| 17 | [077 — Health and metrics](077-health-and-metrics.md) | 032, 014 |
| 18 | [078 — Latency and idle resource benchmarks](078-latency-and-idle-benchmarks.md) | 068, 012 |
| 19 | [188 — Explain why a computer cannot take work](188-factory-diagnostics.md) | — |
| 20 | [192 — Find native Codex under the Tutti service account](192-codex-discovery.md) | 188 |
| 21 | [193 — Detect expired agent sign-in before claiming work](193-agent-readiness.md) | 192 |
| 22 | [194 — Enforce Codex-only execution across workflows](194-codex-only-workflows.md) | 193 |
| 23 | [197 — Export a redacted troubleshooting timeline](197-recovery-audit.md) | 188 |
| 24 | [199 — Require evidence before reporting a verification job passed](199-verification-evidence.md) | 193 |
| 25 | [203 — Run a dependency graph from several epics](203-parallel-issue-workflows.md) | 168, 194 |
| 26 | [204 — Review generated changes and retry rejected work](204-reviewed-issue-workflows.md) | 203 |
| 27 | [207 — Keep Windows jobs running without crash dialogs](207-windows-worker-crash-dialogs.md) | 074, 205 |
| 28 | [208 — Isolate Windows tests from the installed worker](208-windows-test-isolation.md) | 074, 092 |
| 29 | [237 — Define bidirectional CCSDS packets over UDP](237-ccsds-udp.md) | — |
| 30 | [238 — Publish every state message at 20 Hz](238-cyclic-publisher.md) | 237 |
| 31 | [239 — Report node health, resources and connected networks](239-node-metrics.md) | 238 |
| 32 | [240 — Report current work, timing and results](240-job-metrics.md) | 238 |
| 33 | [241 — Emit one event per failure occurrence](241-failure-events.md) | 237 |
| 34 | [242 — Accept one command and reject concurrent requests](242-command-slot.md) | 237 |
| 35 | [243 — Expose node operations as telecommands](243-node-commands.md) | 242 |
| 36 | [244 — Document telemetry and commands in two simple tables](244-message-tables.md) | 238–243 |
| 37 | [245 — Respect Windows Git credentials for publication](245-windows-git-credentials.md) | 235 |
| 38 | [250 — Exchange node packets with the generated Station package](250-station-package.md) | 237–244 |
| 39 | [406 — Recover ready jobs that receive no claim](406-ready-job-claim.md) | 050, 059 |
| 40 | [405 — Prevent stale claims from bypassing retry delays](405-stale-retry-claims.md) | 050, 293 |
| 41 | [409 — Separate dependency waits from dispatch and restart delays](409-dispatch-timing.md) | 240, 302 |
| 42 | [411 — Locate and reduce delays between claim and agent start](411-workspace-start-delay.md) | 409 |
| 43 | [425 — Preserve the Git cause when repository checkout fails](425-checkout-failure-cause.md) | 015, 293 |
| 44 | [426 — File Tutti issues for failed jobs](426-failure-issues.md) | 027, 270 |

## Stream C — UI

| Order | Slice | Depends on |
| --- | --- | --- |
| 1 | [026 — Job detail drawer](026-job-detail-drawer.md) (claimed by stream C during the cut-over) | 023 |
| 2 | [027 — Job toasts](027-job-toasts.md) | 022 |
| 3 | [051 — Computers strip](051-computers-strip.md) | 032, 033, 022 |
| 4 | [040 — Welcome state with create and join dialogs](040-welcome-create-and-join.md) | 038, 039, 023 |
| 5 | [052 — Node settings drawer](052-node-settings-drawer.md) | 047, 048, 039, 041, 042 |
| 6 | [063 — Stream output from remote computers](063-remote-output-stream.md) | 062, 035 |
| 7 | [067 — Mesh banners and the offline state](067-mesh-banners.md) | 051, 042, 030 |
| 8 | [079 — Responsive layouts](079-responsive-layouts.md) | 051, 052, 026 |
| 9 | [080 — Accessibility audit](080-accessibility-audit.md) | 079 |
| 10 | [195 — Check workflow readiness before dispatch](195-workflow-preflight.md) | 188, 194 |
| 11 | [196 — Guide owners through verified repairs](196-recovery-console.md) | 190, 191, 193 |
| 12 | [198 — Verify real work across three computers](198-three-node-canary.md) | 195, 196, 197, 199 |
| 13 | [209 — Preserve multiline editor layout in Windows builds](209-windows-monaco-build.md) | 171 |
| 14 | [213 — Add numeric entry alongside existing Tutti form controls](213-cupola-numeric-field.md) | 081, 083 |
| 15 | [215 — Add range sliders and palette swatches to the Tutti design system and library](215-cupola-visual-controls.md) | 081, 083 |
| 16 | [216 — Navigate an object tree and resize its pane](216-cupola-tree.md) | 081, 083 |
| 17 | [214 — Add suggestions, local date and time, files and destination selection](214-cupola-field-types.md) | 213, 216 |
| 18 | [217 — Compose a resizable Tutti workspace and status strip](217-cupola-shell.md) | 216 |
| 19 | [218 — Browse folders and preview selected objects](218-cupola-browse.md) | 216 |
| 20 | [219 — Search objects and annotations from the workspace](219-cupola-search.md) | 081, 083 |
| 21 | [220 — Display live and fixed time with clocks and timers](220-cupola-time.md) | 081, 083 |
| 22 | [221 — Inspect and annotate selected items in Tutti panels](221-cupola-inspectors.md) | 214, 217 |
| 23 | [222 — Inspect streaming rows and configure table columns](222-cupola-table.md) | 220 |
| 24 | [223 — Show latest values in tables and flowing columns](223-cupola-latest.md) | 222 |
| 25 | [224 — Explore live plots with legends and a shared cursor](224-cupola-plots.md) | 220 |
| 26 | [225 — Configure bar, scatter and series displays](225-cupola-charts.md) | 221, 224, 215 |
| 27 | [226 — Add configurable dial and meter gauges](226-cupola-gauges.md) | 220, 221 |
| 28 | [227 — Compose conditions, filters and summary widgets](227-cupola-conditions.md) | 221 |
| 29 | [228 — Arrange embedded views on a dashboard canvas](228-cupola-canvas.md) | 218 |
| 30 | [229 — Compose flexible panes, tabs and safe linked views](229-cupola-layouts.md) | 228, 221 |
| 31 | [230 — Explore image history with annotations and orientation](230-cupola-imagery.md) | 220, 221, 215 |
| 32 | [231 — Coordinate event tracks on a shared timeline](231-cupola-timeline.md) | 220, 218 |
| 33 | [232 — Review activities in plans, Gantt charts and time lists](232-cupola-plans.md) | 231, 221 |
| 34 | [233 — Capture notes and inspect embedded snapshots](233-cupola-notebook.md) | 218, 220 |
| 35 | [234 — Inspect faults and monitor operational indicators](234-cupola-operations.md) | 217, 221 |
| 36 | [407 — Exclude draining workers from queue availability](407-draining-worker-capacity.md) | 188, 302 |
| 37 | [408 — Reconcile pending cancellation when a worker reconnects](408-offline-cancellation.md) | 054, 263 |
| 38 | [415 — Inspect job history in a full-screen Gantt chart](415-gantt-history.md) | 232 |
| 39 | [416 — Measure historical slot utilization](416-gantt-capacity.md) | 415 |
| 40 | [417 — Estimate execution times](417-gantt-estimates.md) | 415 |
| 41 | [418 — Forecast the job queue](418-gantt-queue.md) | 416, 417 |
| 42 | [419 — Project scheduled and nested workflows](419-gantt-workflows.md) | 418 |
| 43 | [420 — Find and fill idle capacity](420-gantt-gaps.md) | 419 |
| 44 | [427 — Publish workflow health report cards](427-workflow-report-cards.md) | 426, 399 |
| 45 | [428 — Restart workflows from report cards](428-report-card-restarts.md) | 427 |
| 46 | [430 — Keep Report Cards available across saved workflow upgrades](430-report-card-upgrade-compatibility.md) | 345, 427, 428 |
| 47 | [481 — Redesign workflow report cards](481-report-card-redesign.md) | 427, 428, 430 |
| 48 | [525 — Guide agent setup in Settings](525-agent-setup.md) | 052, 193 |
| 49 | [526 — Offer agent setup after creating or joining a factory](526-first-agent.md) | 525 |
| 50 | [527 — Tailor installation help to the worker operating system](527-agent-install-help.md) | 525 |
| 51 | [528 — Refresh agent checks on return](528-agent-refresh.md) | 525 |
| 52 | [529 — Guide the first job through completion](529-first-agent-job.md) | 525 |
| 53 | [530 — Link waiting jobs and workflows to setup](530-agent-repair-links.md) | 525 |
| 54 | [531 — Explain agent readiness across computers](531-peer-agent-readiness.md) | 525 |
| 55 | [532 — Diagnose agent installation compatibility](532-agent-compatibility.md) | 525 |

[002 — Verify the permanent issues host on macOS](002-verify-issues-host-on-macos.md) needs a person at the Mac, and is outside the streams.

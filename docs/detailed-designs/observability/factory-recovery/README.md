# Factory recovery

## Overview

A computer can see the factory yet be unable to run a particular job. These checks separate connectivity, permission and execution evidence. Only the local owner may request repairs.

## Description

**FactoryDiagnostics**. Read the local identity and peer snapshots at one clock instant. Report stale remote facts as unknown. Explain eligibility in order of presence, consent, capacity, required capabilities and dependencies. Reading a report has no side effects.

**PresenceService**. Record only authenticated group and directed announcement times. A matching receipt prefix indicates a return path hint, never identity. Expire hints independently. Old peers may lack receipts.

**NetworkChangeMonitor**. Coalesce owner requests with address changes. For lost peers retry with jitter and a finite budget. During cooldown retain the last attempt and reason. Skip isolated and departed factories.

**UdpMeshTransport**. On wake, a recently closed socket can still hold the unicast port. Allow a short, bounded delay for the old binding to release it. Keep exclusive unicast ownership. Failure leaves the node isolated until another repair. A loopback test exercises repeated wake-ups followed by group and direct delivery.

**AntiEntropy**. Coalesce overlapping origin ranges. Hold a serving permit per peer and origin, limit concurrent transfers, and expire retries using the injected clock. Only advancing contiguous sequences reset the delay.

**AgentResolver**. Honor explicit configuration before the user environment. Search native architecture-specific Codex packages beneath npm and user install roots. Resolve an absolute executable without invoking shell wrappers.

**AgentRegistry**. Serialize probes and publish immutable results together. Run the native version and sign-in status commands without retaining raw credential messages. Temporarily suppress profiles with confirmed authentication failures.

**WorkflowDefinition**. Carry the required profile in the serialized graph and project it into job capabilities. Generated work inherits the constraint. Filter profiles before discovery and recheck availability at execution.

**RecoveryHistory**. Retain bounded, typed transitions in memory. Project relative time and stable aliases at export. Exclude paths, payloads, addresses and messages. Clear history on membership change.

**JobWorker**. Create an isolated fixed JavaScript fixture and execute Node directly for a verification job. Check the runner exit, fresh nonce, fixture version and exact assertion totals. Keep agent exit and runner results separate.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-101 | L1-029 | Give the owner a read-only diagnostic snapshot per computer and per waiting job. |
| L2-102 | L1-029 | Show which direction fails when peers disagree about who is online. |
| L2-103 | L1-029 | Recover from stale multicast membership and one-way Wi-Fi without rejoining the factory. |
| L2-104 | L1-029 | Make a stalled sync visible and resume from the last confirmed range without flooding Wi-Fi. |
| L2-105 | L1-029 | Find a working native Codex installation even when the interactive shell resolves an npm wrapper. |
| L2-106 | L1-029 | Keep an installed but signed-out CLI from repeatedly taking jobs it cannot run. |
| L2-107 | L1-029 | Let owners require Codex throughout a workflow and prevent fallback when it becomes unavailable. |
| L2-110 | L1-029 | Let an owner share evidence across computers without sharing secrets or job content. |
| L2-112 | L1-029 | Distinguish successful CLI exit from a completed test run. A worker that could not launch its test process must never report a passing verification. |

## Diagrams

The owner checks the factory from one computer.

![The owner checks the factory from one computer.](diagrams/context.png)

The local node owns the durable job record.

![The local node owns the durable job record.](diagrams/container.png)

The report reads live evidence.

![The report reads live evidence.](diagrams/component.png)

The view depends on a snapshot provider.

![The view depends on a snapshot provider.](diagrams/classes.png)

Give the owner a read-only diagnostic snapshot per computer and per waiting job.

![FactoryDiagnostics and PeerTable](diagrams/188.png)

Show which direction fails when peers disagree about who is online.

![PresenceService and PeerTable](diagrams/189.png)

Recover from stale multicast membership and one-way Wi-Fi without rejoining the factory.

![NetworkChangeMonitor and AnnounceSignal](diagrams/190.png)

Make a stalled sync visible and resume from the last confirmed range without flooding Wi-Fi.

![AntiEntropy and LedgerStore](diagrams/191.png)

Find a working native Codex installation even when the interactive shell resolves an npm wrapper.

![AgentResolver and IProcessEnvironment](diagrams/192.png)

Keep an installed but signed-out CLI from repeatedly taking jobs it cannot run.

![AgentRegistry and IProcessRunner](diagrams/193.png)

Let owners require Codex throughout a workflow and prevent fallback when it becomes unavailable.

![WorkflowDefinition and JobWorker](diagrams/194.png)

Let an owner share evidence across computers without sharing secrets or job content.

![RecoveryHistory and TimeProvider](diagrams/197.png)

Distinguish successful CLI exit from a completed test run. A worker that could not launch its test process must never report a passing verification.

![JobWorker and IProcessRunner](diagrams/199.png)

## Operator procedure

1. In the data directory of the account running Tutti, create `allowed-agents.txt` with the single line `codex`. The default directory is `%LOCALAPPDATA%\Tutti` on Windows or `~/Library/Application Support/Tutti` on macOS. Restart when idle. A missing file keeps the configured profiles. An empty or unreadable file disables every profile. If `Tutti:AllowedAgents` is configured, the file can restrict that list further.
2. Check `codex login status` under the same account. On Windows, a native binary can be selected with `TUTTI_AGENT_CODEX_BIN`. A stale explicit override blocks discovery until corrected. Check that the service PATH includes Node.js.
3. Open `/diagnostics` (or **Troubleshoot** from a job page or workflow readiness panel). Verify the version, last contact, direction of delivery and free slots. No known peers after a restart means discovery is unknown. A direct reply alone confirms only the direct path. A peer without verification support needs an update.
4. Use **Recheck** for a fresh probe or **Repair connection** to renew local socket membership. A new announcement is evidence of contact. A successful HTTP response alone cannot confirm recovery. Three automatic renewals without contact trigger a five-minute cooldown with jitter.
5. Select the computers and run the checks. The test fixture executes locally. The Codex review uses the normal configured account and can incur usage. Leave the report open for the per-machine comparison. Individual jobs remain in Jobs after navigating away.
6. Export the local timeline when needed. It retains at most 128 events from the last 24 hours in memory, resets on factory change or process restart and uses aliases scoped to a single report.

### Direct reachability checks

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-332 | L1-017 | Check known computers over authenticated direct paths during discovery loss. |

Reuse sealed announcements on the established transport. Throttle probes and replies. Distinguish fresh direct reception from confirmed return traffic and never free job leases on a lost probe.

![Direct reachability checks](diagrams/423.png)

### Agent planning and recovery

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-333 | L1-017 | Give local owner agents a machine-readable history, forecast, diagnosis and recovery command. |

Use the existing local cookie session. Compare successful completions per hour in equal windows. Bound recommended batches by the deficit and planned job cost. Repair only with an explicit mode and verify with fresh diagnostics before reporting results.

![Agent planning and recovery](diagrams/424.png)

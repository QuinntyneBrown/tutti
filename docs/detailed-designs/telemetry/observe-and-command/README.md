# Observe and command a node

## Overview

Any local client can monitor a worker. Authorized operators can send commands independently. Each UDP datagram holds one space packet. Its application process identifier (APID) selects the stream. The node process owns the socket.

## Description

### Define bidirectional CCSDS packets over UDP

When neither endpoint is supplied, the host sets `Tutti:Telemetry:Listen` to `127.0.0.1:47703` and `Tutti:Telemetry:Destination` to `127.0.0.1:47702`. An explicit routing configuration replaces this pair. Set one endpoint for one-way operation or both to numeric IP:port endpoints of the same family. Use `off` to disable an endpoint. Keep explicit grants and command authentication unchanged. Test hosts opt out or choose ephemeral ports so they can run alongside the installed service.

```mermaid
flowchart LR
    A[Node startup] --> B{Explicit endpoints?}
    B -->|No| C[Loopback pair]
    B -->|Yes| D[Use configured directions]
    C --> E[UDP link]
    D --> E
    E --> F[Publish every 50 ms]
    E --> G[Check target, signature and permissions]
    G --> H[Reply to sender]
```

Set PathMtu (default 1500 bytes) to the smallest link MTU. The payload limit reserves 48 bytes for IPv6 and UDP. Use a protected network because UDP exposes telemetry in clear text.

The [CCSDS primary header](https://ccsds.org/Pubs/133x0b2e2.pdf) uses three big-endian words. Word one holds version 0, type 0 for telemetry or 1 for commands, secondary header present and an 11-bit APID (1–20 state, 21 failures, 22 responses, 100 commands). Word two holds flags 11 and a wrapping 14-bit sequence per APID. Word three counts bytes after byte 5 minus one. Byte 6 selects schema 1. Bytes 7–14 hold signed Unix milliseconds UTC and bytes 15–30 hold the RFC 4122 node UUID in network order (command target or telemetry source). Byte 31 begins a UTF-8 JSON object. Invalid envelopes have no effect. A disabled listener accepts nothing.

### Publish every state message at 20 Hz

CyclicPublisher runs only with a destination. A monotonic deadline advances by 50 ms per tick and skips elapsed intervals. Each cycle reads one immutable snapshot from each source. Source loops refresh independently. The envelope carries cycle, capturedMs, sampledMs, ageMs, stale and data. Missing samples carry null times and stale=true. APIDs 1–12 cover Identity, Lifecycle, Process, CPU, Memory, Runtime, Disk, Interfaces, Membership, Peers, Transport and Publisher. APIDs 13–20 cover Queue, Job, Workflow, Agent, Progress, Timing, Result and Command. Publisher reports local drops including socket errors. UDP cannot confirm remote receipt.

### Report current work, timing and results

WorkSource counts every job by status and rotates local running rows in job ID order. Job, Progress, Timing and Result identify attempts by the claim origin UUID and ledger sequence. Worker activity supplies the actual agent and stage. Workflow membership comes from direct cards or generated tasks. Repository URLs omit credentials, query and fragment. The result query selects by completion time independently of queue paging. Each sample rotates through artifact IDs.

`WorkSource` (`SampleSource`, refreshing every 250 ms) captures immutable snapshots for APIDs 13–20 alongside `MachineSource` (APIDs 1–11) and `CyclicPublisher` (APID 12):

- **13 Queue**: total, blocked, queued, running, succeeded, failed, cancelled, localRunning, localClaiming, claimConflicts, oldestQueuedMs
- **14 Job**: active, jobId, attemptId, attempt, maxAttempts, title, priority, status, repository, branch, targetRef, cancelRequested, clientName, retryOf
- **15 Workflow**: totalRuns, activeRuns, reviewRuns, failedRuns, activeWorkflowId, activeWorkflowTitle, activeWorkflowStatus, activeWorkflowJobCount, cardId, parentJobId, taskStage
- **16 Agent**: installedCount, profileCount, healthy, activeAgent, activeModel, degradedReason
- **17 Progress**: active, jobId, attemptId, stage, activeTask, outputLines, outputBytes, lastOutputAgeMs, lastHeartbeatAgeMs
For [409](../../../issues/409-dispatch-timing.md), read the parent completion times and workflow release event when loading the local attempt. Start at creation and advance to the latest prerequisite. For retries take the maximum of that time, requeue, retry deadline and last hold release. Subtract from the winning claim only when ordered. Keep the original queue timestamps for compatibility. Recovery overlaps preparation and must not be summed into total time.

- **18 Timing**: active, jobId, attemptId, queuedMs, claimedMs, preparationMs, queueDelayMs, elapsedMs, retries, lastDurationMs, completedCount, avgDurationMs, createdMs, startedMs
- **19 Result**: hasResult, jobId, attemptId, artifactId, artifactBytes, attempt, outcome, exitCode, finalDurationMs, completedMs, branch, headCommit, artifactCount, artifacts (bounded to 6 paths), reason, succeededTotal, failedTotal, cancelledTotal (preserved while idle)
- **20 Command**: hasCommand, id, command, status, acceptedMs, finishedMs, active, durationMs

### Emit one event per failure occurrence

`FailureEvents` emits best-effort APID 21 packets on distinct failure transitions (`JobFailed`, `NodeFailed`, `NetworkFailed`, `CommandFailed`). Each event carries `eventType`, `eventId` (UUID), `utcMs`, `nodeId`, `operation`, `jobId`, `commandId`, `severity`, `errorCode` and a `Redactor`-sanitized `reason`. Active fault keys `(eventType, faultKey)` suppress duplicate emissions while the same fault persists; clearing the fault on recovery allows a future recurrence to emit with a fresh `eventId`. `FailureObserver` bridges `CommandSlot.Failed`, local failed attempts from `LocalLedger.Recorded`, storage health degradation and mesh network faults into `FailureEvents`. Cyclic 20 Hz ticks never replay APID 21 events.

The observer subscribes before the worker starts and only with a destination. Storage and mesh transitions trigger notifications even between samples. Repeated peer delivery failures reset on a fresh announcement. Failed local completions and charged requeues carry ledgerSequence. Network and peer correlations use networkId and peerId. Unrelated identifiers are null. The observer enqueues only known operations and fixed reasons, excluding raw job summaries and exception messages. The bounded queue drops on overflow. The sender waits for socket binding and sends each occurrence once without retaining terminal jobs or commands.

### Accept one command and reject concurrent requests

Configure `Tutti:Telemetry:Operators:<name>` with KeyVariable naming an environment variable holding a random 32-byte Base64 key and Commands listing allowed operation names. Use separate keys per operator. No grants exist by default. Set CommandTimeoutSeconds (default 30). APID 100 carries exactly operator, id (nonempty UUID), command, parameters (object) and mac (Base64 HMAC-SHA256). Sign UTF-8 lines tutti-command-v1, target UUID, sequence, UTC milliseconds, operator, ID, command and raw parameters JSON, separated by LF without a trailing newline. Use lowercase dashed UUIDs, decimal numbers and ASCII identifiers. Only authenticated requests within 30 seconds may run. A local SQLite journal records authenticated fresh IDs before admission, including Busy responses. APID 22 returns id and status to the source. The receive loop reserves the slot before scheduling work. Timeout requests cancellation and waits for the handler to return. UDP responses and telemetry require a protected network.

A station gets Accepted then Completed, Failed, Cancelled or TimedOut. Immediate rejections are Invalid, Unauthorized, Expired, Duplicate, Forbidden, Unavailable (journal failure) or Busy. Requests without a usable ID are ignored. The singleton CommandSlot exposes the accepted or last finished command with its ID, name, status and UTC millisecond timestamps. Failed and TimedOut notify observers once. Retain commands.db with the node identity. Each authenticated fresh request consumes one row for the life of the node.

### Report node health, resources and connected networks

MachineSource caches one sample per second outside the send loop. A sample expires after three seconds. Each Interfaces or Peers packet selects one row by cycle modulo row count. An empty set has a null item. Factory and peer projections exclude secrets. Rates use consecutive counters and elapsed time. A first reading, a counter reset or unavailable platform statistics yield null. Interface receive loss measures local discards and errors, not end-to-end delivery. Disk rates refer to process I/O.

### Expose node operations as telecommands

Each operation requires its exact name in the operator grant. The node host remains reachable. StopNode blocks admission and requeues running jobs without charging attempts. StartNode clears that temporary stop without overriding owner settings. ProbeAgents refreshes availability. UpdateSettings takes a settings object validated like the local settings endpoint.

CreateFactory takes name. Connect takes networkId (factory UUID). Configure Tutti:Telemetry:Networks with UUID keys and environment variable names holding join codes. The decoded ID must match. Disconnect takes networkId and mode (Requeue or Cancel) and performs the normal leave, including clearing the local ledger. RotateSecret takes networkId. Neither keys nor join codes travel over UDP.

SubmitJob takes draft (owner job schema, no callbacks). PickUpJob, CancelJob, RetryJob and RetryCallback take jobId. Cancel and retry require a locally submitted job. Callback retry additionally requires the local signing secret and a failed callback. Pickup shares admission with automatic scheduling, checks capabilities, slots, competing claims and worker availability, and awaits the winning ledger claim. A command timeout cannot cancel a claimed job. Read operations stay on telemetry and the local API. Client credentials, workflows and host administration are outside node and job control.

### Document telemetry and commands in two simple tables

[docs/telemetry.md](../../../telemetry.md) lists every cyclic state message (APIDs 1–20), failure event (APID 21) and response (APID 22) data point in one flat three-column table (`Message name`, `Data point name`, `Description`). [docs/commands.md](../../../commands.md) lists every telecommand and parameter in a matching three-column table (`Command name`, `Parameter`, `Description`), using `—` for parameterless commands and keeping wire details in this design document.

### Share packet framing with the station

Restore the pinned Station archive from the backend feed. The generated codec owns header layout, packet bounds and strict JSON object parsing. Its envelope API carries heterogeneous samples and failure events without narrowing timestamps or losing nulls. The listener passes the original command body to CommandSlot so it can distinguish malformed requests with a usable ID from packets to discard. Replies use the typed command response. Socket routing, sequence allocation, target matching and operator policy stay in Tutti.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-237 | L1-030 | The node shall exchange bounded CCSDS packets over configurable UDP endpoints. |
| L2-238 | L1-030 | The publisher shall send twenty state groups every 50 ms independently of job execution. |
| L2-242 | L1-030 | The node shall authenticate, authorize and validate commands and admit at most one at a time. |
| L2-239 | L1-030 | Operators shall see node health, resource utilization, network membership and peer reachability without credentials. |
| L2-240 | L1-030 | The node shall publish queue, current job, workflow, agent, progress, timing, last result and command state across APIDs 13–20, preserving the last result while idle. |
| L2-243 | L1-030 | The node shall restrict typed telecommands to granted operations and preserve worker, network and job ownership rules. |
| L2-241 | L1-030 | The node shall emit one failure event on APID 21 per distinct occurrence with sanitized reason and recurrence deduplication. |
| L2-244 | L1-030 | The repository shall document every telemetry field and command parameter in two concise three-column Markdown tables. |
| L2-250 | L1-030 | Use the generated Station codec on both UDP paths. |

## Diagrams

The operator targets a particular node.

![Context](diagrams/context.png)

The ground station and node exchange datagrams on a trusted network.

![Containers](diagrams/container.png)

The transport checks the envelope before passing a command to a handler.

![Components](diagrams/component.png)

The packet codec separates wire validation from socket lifetime.

![Types](diagrams/classes.png)

Receivers can identify and decode packets from every node.

![Define bidirectional CCSDS packets over UDP](diagrams/237.png)

Operators receive a coherent snapshot every 50 ms from each running node.

![Publish every state message at 20 Hz](diagrams/238.png)

Given signed requests from two operators, when one is pending or executing then the other gets Busy immediately and neither ID can execute twice, even after restart.

![Accept one command and reject concurrent requests](diagrams/242.png)

Operators can identify saturated machines and disconnected peers.

![Report node health, resources and connected networks](diagrams/239.png)

Given a stopped worker, when the station requests StartNode then the same supervisor can resume eligible claims. Connect uses a provisioned membership and Disconnect checks its ID.

![Expose node operations as telecommands](diagrams/243.png)

Distinct failures emit once on APID 21 with a redacted reason, suppress duplicates while persistent, and assign a new ID after recovery.

![Emit one event per failure occurrence](diagrams/241.png)

Queue, active job, workflow, agent, progress, timing, preserved last result and command slot state publish on APIDs 13–20.

![Report current work, timing and results](diagrams/240.png)

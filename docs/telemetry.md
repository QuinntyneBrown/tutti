# Node telemetry

The default destination is UDP `127.0.0.1:47702`. Publishing starts without a receiver.

All cyclic state messages, failure events and command responses emitted by a Tutti node. See [Observe and command](detailed-designs/telemetry/observe-and-command/README.md) for transport and encoding details.

| Message name | Data point name | Description |
| --- | --- | --- |
| Envelope | cycle | Monotonic cyclic publish counter |
| Envelope | capturedMs | Capture timestamp in Unix milliseconds UTC |
| Envelope | sampledMs | Source sample timestamp in Unix milliseconds UTC |
| Envelope | ageMs | Elapsed age since sample in milliseconds |
| Envelope | stale | True when sample is missing or expired |
| Envelope | data | Payload object for the state group |
| Identity | nodeId | Unique node UUID |
| Identity | name | Owner-configured node display name |
| Identity | version | Node software version string |
| Identity | os | Operating system description |
| Identity | osArch | Operating system processor architecture |
| Identity | processArch | Running process processor architecture |
| Identity | framework | .NET runtime framework description |
| Identity | is64BitProcess | True when node runs 64-bit process |
| Identity | is64BitOperatingSystem | True when host uses 64-bit OS |
| Lifecycle | ready | True when node can accept jobs |
| Lifecycle | blocker | Active readiness blocker code or null |
| Lifecycle | storage | Local storage health status |
| Lifecycle | accepting | True when owner consents to jobs |
| Lifecycle | slots | Maximum concurrent job slots |
| Lifecycle | running | Currently executing local job count |
| Lifecycle | claiming | Local jobs awaiting claim confirmation |
| Lifecycle | free | Available job slots on this node |
| Lifecycle | installed | Number of installed agent CLIs |
| Lifecycle | consented | True when owner consent timestamp exists |
| Lifecycle | retentionDays | Ledger history retention window in days |
| Lifecycle | startedMs | Process start time in Unix milliseconds |
| Lifecycle | uptimeMs | Process uptime in milliseconds |
| Lifecycle | hostUptimeMs | Host operating system uptime in milliseconds |
| Process | pid | Operating system process identifier |
| Process | processName | Operating system process name |
| Process | threads | Active OS thread count |
| Process | handles | Open OS handle count or null |
| Process | workingSet64 | Resident working set in bytes |
| Process | peakWorkingSet64 | Peak resident working set in bytes |
| Process | privateMemorySize64 | Private committed memory in bytes |
| Process | virtualMemorySize64 | Virtual address space size in bytes |
| Process | peakVirtualMemorySize64 | Peak virtual memory size in bytes |
| Process | pagedMemorySize64 | Paged memory size in bytes |
| Process | peakPagedMemorySize64 | Peak paged memory size in bytes |
| CPU | cores | Logical CPU core count |
| CPU | hostPercent | Host CPU utilization percent or null |
| CPU | processPercent | Process CPU utilization percent or null |
| CPU | cpuMs | Cumulative process CPU time in milliseconds |
| CPU | userMs | Cumulative user-mode CPU time in milliseconds |
| CPU | kernelMs | Cumulative kernel-mode CPU time in milliseconds |
| CPU | threads | Available worker threads in thread pool |
| CPU | ports | Available completion port threads in pool |
| CPU | threadCount | Active thread pool thread count |
| CPU | pendingWorkItemCount | Queued thread pool work item count |
| CPU | completedWorkItemCount | Cumulative completed thread pool work items |
| Memory | workingBytes | Process working set memory in bytes |
| Memory | totalAvailableMemoryBytes | Total memory available to GC in bytes |
| Memory | memoryLoadBytes | Current system memory load in bytes |
| Memory | highMemoryLoadThresholdBytes | High memory pressure threshold in bytes |
| Memory | totalCommittedBytes | Total GC committed memory in bytes |
| Memory | heapSizeBytes | Managed GC heap size in bytes |
| Memory | fragmentedBytes | Managed GC heap fragmentation in bytes |
| Memory | managedBytes | Currently allocated managed memory in bytes |
| Memory | allocatedBytes | Cumulative managed bytes allocated since start |
| Memory | headroomBytes | Remaining available memory headroom in bytes |
| Runtime | isServerGC | True when server garbage collector active |
| Runtime | latency | Active GC latency mode name |
| Runtime | maxGeneration | Highest supported GC generation index |
| Runtime | gen0 | Generation 0 garbage collection count |
| Runtime | gen1 | Generation 1 garbage collection count |
| Runtime | gen2 | Generation 2 garbage collection count |
| Runtime | pauseTimePercentage | Percent of time spent in GC pauses |
| Runtime | pinnedObjectsCount | Currently pinned managed object count |
| Runtime | finalizationPendingCount | Objects waiting for finalization count |
| Runtime | promotedBytes | Bytes promoted during last collection |
| Runtime | index | Last garbage collection sequence index |
| Runtime | generation | Generation collected by last GC |
| Runtime | concurrent | True when last GC ran concurrently |
| Runtime | compacted | True when last GC compacted heap |
| Runtime | pauseMs | Total cumulative GC pause time in milliseconds |
| Disk | availableBytes | Free space available to user in bytes |
| Disk | totalBytes | Total volume capacity in bytes |
| Disk | freeBytes | Total free volume space in bytes |
| Disk | usedPercent | Disk volume utilization percent or null |
| Disk | readBytes | Cumulative process bytes read from disk |
| Disk | writtenBytes | Cumulative process bytes written to disk |
| Disk | readBytesPerSecond | Process disk read throughput in bytes/second |
| Disk | writeBytesPerSecond | Process disk write throughput in bytes/second |
| Interfaces | count | Total discovered host network interface count |
| Interfaces | item.id | Rotating interface OS identifier |
| Interfaces | item.name | Rotating interface display name |
| Interfaces | item.type | Rotating interface media type |
| Interfaces | item.state | Rotating interface operational link state |
| Interfaces | item.speedBps | Rotating interface link speed in bits/second |
| Interfaces | item.mesh | True when interface carries mesh traffic |
| Interfaces | item.addresses | Up to six unicast IP addresses |
| Interfaces | item.addressCount | Total unicast IP address count |
| Interfaces | item.rxBytes | Cumulative received bytes on interface |
| Interfaces | item.txBytes | Cumulative transmitted bytes on interface |
| Interfaces | item.rxBytesPerSecond | Receive throughput in bytes per second |
| Interfaces | item.txBytesPerSecond | Transmit throughput in bytes per second |
| Interfaces | item.rxErrors | Cumulative receive error packet count |
| Interfaces | item.rxDropped | Cumulative discarded receive packet count |
| Interfaces | item.rxPackets | Cumulative received packet count |
| Interfaces | item.txErrors | Cumulative transmit error packet count |
| Interfaces | item.txDropped | Cumulative discarded transmit packet count |
| Interfaces | item.lossPercent | Local receive error and discard percent |
| Membership | factoryId | Current factory UUID or null |
| Membership | factoryName | Current factory display name or null |
| Membership | epoch | Current factory secret rotation epoch |
| Membership | joined | True when node belongs to factory |
| Membership | mode | Mesh interface selection mode |
| Membership | group | Mesh multicast IP address |
| Membership | multicastPort | Mesh multicast UDP port number |
| Membership | unicastPort | Mesh unicast UDP port number |
| Membership | interfaceCount | Number of active mesh interfaces |
| Membership | peerCount | Total known factory peer count |
| Membership | online | Currently online factory peer count |
| Membership | faulted | True when mesh selection reported error |
| Peers | count | Total known factory peer count |
| Peers | item.nodeId | Rotating peer node UUID |
| Peers | item.name | Rotating peer display name |
| Peers | item.status | Rotating peer liveness status |
| Peers | item.address | Rotating peer unicast IP address |
| Peers | item.port | Rotating peer unicast UDP port |
| Peers | item.protocolVersion | Rotating peer mesh protocol version |
| Peers | item.totalSlots | Rotating peer total job slots |
| Peers | item.freeSlots | Rotating peer free job slots |
| Peers | item.accepting | True when rotating peer accepts jobs |
| Peers | item.clockSkew | True when peer clock skew detected |
| Peers | item.unreachable | True when directed sends failed |
| Peers | item.cpu | Rotating peer CPU utilization percent |
| Peers | item.latencyMs | Rotating peer round-trip latency in milliseconds |
| Peers | item.running | Rotating peer running job count |
| Peers | item.lastSeenMs | Peer last contact in Unix milliseconds |
| Peers | item.silenceMs | Elapsed time since last contact in milliseconds |
| Transport | sent | Cumulative mesh datagrams sent |
| Transport | received | Cumulative mesh datagrams received |
| Transport | rejected | Cumulative rejected mesh datagrams |
| Transport | sentPerSecond | Mesh datagram send rate per second |
| Transport | receivedPerSecond | Mesh datagram receive rate per second |
| Transport | authFailures | Mesh datagrams rejected for bad authentication |
| Transport | maxDatagram | Maximum mesh datagram size in bytes |
| Transport | publisherEnabled | True when telemetry destination is configured |
| Transport | listenerEnabled | True when command listener is configured |
| Publisher | missed | Skipped 50 ms publish tick count |
| Publisher | dropped | Locally dropped telemetry packet count |
| Publisher | errors | Telemetry socket transmit error count |
| Publisher | sent | Successfully transmitted telemetry packet count |
| Publisher | periodMs | Configured publish interval in milliseconds |
| Publisher | groups | Total cyclic state message group count |
| Publisher | pathMtu | Configured network path MTU in bytes |
| Queue | total | Total jobs tracked in recent window |
| Queue | blocked | Jobs waiting on upstream dependencies |
| Queue | queued | Jobs queued and ready to claim |
| Queue | running | Jobs currently running across factory |
| Queue | succeeded | Jobs completed with success outcome |
| Queue | failed | Jobs completed with failure outcome |
| Queue | cancelled | Jobs ended by cancellation |
| Queue | localRunning | Jobs currently running on this node |
| Queue | localClaiming | Jobs currently being claimed here |
| Queue | claimConflicts | Cumulative job claim conflicts lost |
| Queue | oldestQueuedMs | Oldest queued job creation in Unix milliseconds |
| Job | attemptId | Claim origin and ledger sequence identifying this attempt |
| Job | active | True when this node runs job |
| Job | jobId | Active job UUID or null |
| Job | attempt | Current 1-based job attempt number |
| Job | maxAttempts | Maximum allowed attempts for active job |
| Job | title | Active job title or null |
| Job | kind | Active job work kind or null |
| Job | priority | Active job scheduling priority or null |
| Job | status | Active job ledger status or null |
| Job | repository | Repository URL without credentials, query or fragment |
| Job | branch | Active job output branch or null |
| Job | targetRef | Active job target git ref |
| Job | cancelRequested | True when job cancellation was requested |
| Job | clientName | Submitting client name or null |
| Job | retryOf | Original job UUID when retried |
| Workflow | cardId | Workflow card number for this job or generator |
| Workflow | parentJobId | Generator job UUID for a generated task |
| Workflow | taskStage | Current generated task processing stage |
| Workflow | totalRuns | Total recent workflow run count |
| Workflow | activeRuns | Currently queued or running workflow count |
| Workflow | reviewRuns | Workflow runs awaiting human review |
| Workflow | failedRuns | Workflow runs in failed state |
| Workflow | activeWorkflowId | Active workflow run UUID or null |
| Workflow | activeWorkflowTitle | Active workflow run title or null |
| Workflow | activeWorkflowStatus | Active workflow run status or null |
| Workflow | activeWorkflowJobCount | Job count in active workflow run |
| Agent | installedCount | Installed agent CLI count |
| Agent | profileCount | Total configured agent profile count |
| Agent | healthy | True when usable agents are healthy |
| Agent | activeAgent | Profile selected by the worker for this attempt |
| Agent | activeModel | Configured default model name or null |
| Agent | degradedReason | Agent degradation reason or null |
| Progress | attemptId | Attempt responsible for these progress measurements |
| Progress | active | True when active job is progressing |
| Progress | jobId | Active job UUID or null |
| Progress | stage | Current job stage or kind |
| Progress | activeTask | Current active job title or task |
| Progress | outputLines | Output lines emitted during this attempt |
| Progress | outputBytes | UTF-8 output bytes this attempt, excluding timestamps and separators |
| Progress | lastOutputAgeMs | Elapsed time since last output in milliseconds |
| Progress | lastHeartbeatAgeMs | Elapsed time since last heartbeat in milliseconds |
| Timing | jobId | Running job UUID or last local completion |
| Timing | attemptId | Claim identifier for the timed attempt |
| Timing | queuedMs | Submission or requeue time in Unix milliseconds |
| Timing | claimedMs | Claim time in Unix milliseconds |
| Timing | preparationMs | Time between claim and agent start in milliseconds |
| Timing | active | True when timing reflects running job |
| Timing | queueDelayMs | Legacy creation or requeue to claim, including waits |
| Timing | dependencyWaitMs | Creation through the final prerequisite, zero for independent jobs |
| Timing | dispatchDelayMs | Eligibility through claim, excluding hold and retry delay |
| Timing | recoveryMs | Requeue through next start, including backoff and preparation |
| Timing | elapsedMs | Elapsed time of running job in milliseconds |
| Timing | retries | Prior attempt count on tracked job |
| Timing | lastDurationMs | Last finished job duration in milliseconds |
| Timing | completedCount | Total finished job runs recorded |
| Timing | avgDurationMs | Mean completed job duration in milliseconds |
| Timing | createdMs | Active job creation in Unix milliseconds |
| Timing | startedMs | Active job start in Unix milliseconds |
| Result | attemptId | Final attempt claim identifier |
| Result | artifactId | Rotating UUID covering every published artifact |
| Result | artifactBytes | Total published artifact size in bytes |
| Result | hasResult | True when last finished result exists |
| Result | jobId | Last finished job UUID or null |
| Result | attempt | Final attempt count of last job |
| Result | outcome | Terminal status of last finished job |
| Result | exitCode | Process exit code of last job |
| Result | finalDurationMs | Total duration of last job in milliseconds |
| Result | completedMs | Completion time in Unix milliseconds UTC |
| Result | branch | Pushed git branch of last job |
| Result | headCommit | Head git commit hash of last job |
| Result | artifactCount | Published artifact count for last job |
| Result | artifacts | Up to six published artifact filenames |
| Result | reason | Terminal failure or cancellation reason |
| Result | succeededTotal | Cumulative succeeded job count |
| Result | failedTotal | Cumulative failed job count |
| Result | cancelledTotal | Cumulative cancelled job count |
| Command | hasCommand | True when any command was accepted |
| Command | id | Current or last command UUID |
| Command | command | Current or last telecommand name |
| Command | status | Current or last command execution status |
| Command | acceptedMs | Command acceptance time in Unix milliseconds |
| Command | finishedMs | Command completion time in Unix milliseconds |
| Command | active | True while command holds execution slot |
| Command | durationMs | Command elapsed or final duration in milliseconds |
| FailureEvent | eventType | Failure kind: JobFailed, NodeFailed, NetworkFailed, CommandFailed |
| FailureEvent | eventId | Unique UUID for this failure occurrence |
| FailureEvent | utcMs | Failure detection time in Unix milliseconds UTC |
| FailureEvent | nodeId | Originating node UUID |
| FailureEvent | operation | Subsystem or operation experiencing failure |
| FailureEvent | jobId | Related job UUID or null |
| FailureEvent | commandId | Related command UUID or null |
| FailureEvent | ledgerSequence | Local ledger sequence of the failed attempt or null |
| FailureEvent | networkId | Target or current factory UUID or null |
| FailureEvent | peerId | Unreachable peer UUID or null |
| FailureEvent | severity | Failure severity level text |
| FailureEvent | errorCode | Machine-readable failure classification code |
| FailureEvent | reason | Redacted human-readable failure description |
| CommandResponse | id | Echoed request command UUID |
| CommandResponse | status | Admission or terminal command outcome status |

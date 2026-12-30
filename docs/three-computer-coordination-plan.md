# Why ready work waits on a three-computer Tutti factory

Investigation and repair plan · 29 December 2026 · [Tracking epic 410](issues/410-factory-coordination.md)

**First decision:** Did a capable idle worker know that the job was ready? Follow the same job on the submitter and both workers before changing any scheduler settings. If a worker lacked a required event, repair delivery. If it had a complete job, inspect its eligibility decision and wake-up. If it already claimed the job, measure checkout and input assembly. Each failure needs a different fix.

The target is the elapsed time of the same work in one terminal, with independent work running concurrently where possible. Measure time to a verified result and the cost of each handoff. CPU utilization alone cannot show whether parallel work exists or whether an agent is waiting on a provider.

## Incident evidence

Times are UTC on 2026-12-29. These are observations from the Mac's API and logs, including its view of two Windows peers. Their local ledgers have not yet been compared. Job IDs below are unique prefixes in the 46-job snapshot. Times are rounded.

| Observation | What it establishes | What to check next |
| --- | --- | --- |
| Inventory finished at 22:36:13. Audit `d4853b56` first showed a claim at 22:56:58, started at 22:57:11 and finished at 22:58:18. | About **1,245 s before claim**, 13 s preparing and 67 s running. The handoff cost almost 19 times the work. | Find the first peer missing creation or completion, or its reason for declining. |
| Design finished at 22:50:18. Implementation `de73e1d3` was claimed at 22:56:58 and started at 22:57:32. | A second independent job waited about 400 s before claim. Both claims coincided with the Mac becoming available after an update. | Repeat with the Mac held and then released. Check remote progress while it is held. |
| Between 22:45 and 23:30, the Mac logged 126 “Served” entries and 118 interrupted transfers, including 116 PeerUnreachable and two TimedOut. Attempted ranges grew from roughly 1,500 to over 2,100 events. | Repeated transfer trouble. “Served” is logged before sending. The counts are separate log entries, not a measured success rate. | Match ranges to receiver acknowledgements and durable sequence advancement. Determine whether the missing events belong to these jobs. |
| At 23:30:43 diagnostics showed Mac 2, Windows laptop 2 and M5 8 slots free. Both peers were online and direct-only after briefly appearing suspect. The Mac reported no outstanding inbound sync. | Presence reached the Mac. Its empty inbound list says nothing about missing Mac events on Windows. | Measure all six directed paths. Check group delivery, direct replies and payload transfer separately. |
| At 23:30 there were two running jobs on the Mac and one blocked verifier, no queued jobs. The verifier `42d49028` depends on `de73e1d3`. | At that instant the graph had no additional ready step. Running copies on idle peers could duplicate publication. | Measure runnable width over time. Split only independent steps with a defined integration point. |
| The 0.1.316 deploy log recorded an immediate install request. Two jobs stopped at 23:19:39 and were reclaimed about six seconds later. Both later requeued for usage limits. At 23:26:04 implementation was claimed again and started at 23:28:39. | The **155 s after claim** is distinct from dispatch delay. A restart, a quota change and a slow preparation all occurred. | Time reuse, Git work, input fetch, provider selection and first useful output independently. |
| `dc5e4ecc` had two checkout requeues. A claim at 22:48:06 preceded the recorded retry deadline of 22:50:16. Cancellation was requested at 22:59:30. The final result was checkout failure at 23:22:01. | A running label outlived visible evidence of execution. A cancellation request did not prove a stop. | Reconstruct attempt order, actual process ownership and which terminal event was valid on each replica. |

**Leading hypothesis.** Small ledger events normally travel by multicast. A peer can remain visible via direct announcements while missing a job or its prerequisite. If bulk repair also stalls, an idle peer may have nothing eligible in its local queue. Two jobs starting together when the Mac became available fits this explanation. It also fits a stale worker wake or a shared eligibility restriction. A later direct-only snapshot cannot prove the earlier network state. Reject the delivery hypothesis for any attempt where an idle eligible worker demonstrably applied every required event on time.

## First hour of investigation

| When | Owner | Action and exit evidence |
| --- | --- | --- |
| 0–10 min | Operator | Capture the three views below while the symptom is present. Record build, clock offset, update hold and active attempts. Preserve logs before a restart. Keep normal draining enabled. |
| 10–25 min | Scheduler and mesh engineers | Join the job timeline across nodes. Identify the first missing or delayed transition for the audit, implementation and a healthy control. Produce a table of observed times, unknowns and exclusion reasons. |
| 25–45 min | Test engineer | In an isolated three-node factory, run the small fixtures below. Change one variable per run. Reproduce the first bad transition with a deterministic failing test. |
| 45–60 min | Incident lead | Rank lost seconds on the critical path. Assign the first supported fix and a rollback owner. If reproduction fails, ship only the missing diagnostics and repeat against the next real stall. |

These are investigation time boxes, not estimates for completing repairs. Do not wait for the next five-minute report to capture a subsecond transition.

### Capture the same job on all three machines

Use each node's own authenticated local UI or loopback API. Resolve a prefix to the full ID from the submitting node, then use that **same ID** on every node. Record a missing job explicitly. A peer list from one node cannot substitute for the other two views.

| Read-only source | Fields to retain |
| --- | --- |
| `GET /api/node`, `/api/peers`, `/api/health` | UTC sample time, node alias, version, acceptance, update state, configured and reported free slots, running IDs, last contact, status, latency and clock skew |
| `GET /api/jobs?limit=200` and subsequent cursors, `/api/jobs/{id}` | Status, dependencies, local-only scope, required capabilities, tier, holds, retry deadline, assigned node, last heartbeat, agent activity and waiting reason |
| `GET /api/jobs/{id}/events` for job and parents | Event type, origin, sequence, logical ordering, event time, attempt, requeue cause, first start, completion and cancellation. Use ordinary JSON. |
| Owner session `GET /api/diagnostics?jobId={id}` and `/api/diagnostics/export` | Per-node exclusion reason, path freshness, outstanding ranges, retries and last contiguous advance. Capture the receiver's view too. |
| Node and installer logs | Claim decisions, checkout phase, transfer outcome, update request, worker stop, restart and quota transitions. On the Mac inspect `~/Library/Logs/Tutti/node.log` and `deploy.log`. |

For a live reproduction sample the summaries once per second for 60 seconds around the handoff. Use event timestamps and local monotonic instrumentation for shorter intervals. Keep five-minute snapshots for trends. Save a redacted evidence bundle per run with the build, test seed, topology and fixture revision. Exclude credentials, cookies, prompts, outputs, personal paths and repository contents. Missing samples stay unknown. Never infer completion from an API timeout, disappearing row or quiet terminal.

### Build one timeline per attempt

1. Record creation, last successful prerequisite, holds released, retry due, first eligible free slot, first intent, winning claim, workspace ready, inputs ready, JobStarted, first agent activity, verified result and next-step readiness. Include origin and sequence for every event. Key retries by claim origin and sequence, since some requeues reuse an attempt count.
2. On each receiver add local receipt, durable application, dependency evaluation, worker wake, candidate scan and decision. These timestamps require new instrumentation where absent. A replicated event's original timestamp is **not** its receipt time. Use monotonic durations within a node and calibrated UTC across nodes. Flag uncertain ordering when clock error exceeds the interval.
3. Earliest eligible time is the latest of creation, successful prerequisites, retry deadline and hold release. Separate time with no eligible slot from time with an eligible slot but no claim. Measure preparation from claim to JobStarted. Measure model startup separately. Attribute an interruption from requeue to the replacement start without counting previous execution again.
4. For each second compute the maximum matching of ready jobs to compatible free slots, respecting locality, tiers, folder locks and publication rights. Integrate unmatched opportunities over time. One ready job and ten compatible slots create at most one missed opportunity per second. For a fan-in, sum delays only along the longest dependency path.
5. Publish a per-attempt row with the interval, observed cause, evidence source, confidence and next action. Compare p50, p95, maximum and sample count for each phase. Show failures, cancellations and retries alongside successful timings.

## Decide what to fix

Work down this table in order for each stalled attempt. Implement only branches supported by the capture or an isolated reproduction.

| First bad transition | Discriminating test | Repair if confirmed | Owner and code |
| --- | --- | --- | --- |
| Job or parent missing on a peer | Compare origin sequences on all nodes. Drop group traffic in one direction while keeping direct announcements healthy. Repeat with a small job and a large prompt. | Deliver missing critical events through bounded directed repair, preserve original identity and deduplicate on application. Test recovery while older history is syncing. | Mesh · [412](issues/412-direct-only-delivery.md) · [replication](../backend/src/Tutti.Node/Ledger/LedgerReplication.cs), [presence](../backend/src/Tutti.Node/Presence/Presence.cs) |
| Digest gap persists | Replay a growing 1,500–2,200 event gap. Interrupt the first batch, then lose its acknowledgement. Compare requested range, bytes sent, applied range and contiguous high-water mark. Include compacted heartbeat ranges. | Resume at verified progress, reduce failing batch size, bound concurrent repairs and back off without starving fresh events. Count prepared, sent and applied separately. | Mesh · [404](issues/404-ledger-repair-progress.md) · [repair](../backend/src/Tutti.Node/Ledger/AntiEntropy.cs), [transfer](../backend/src/Tutti.Node/Mesh/TransferService.cs) |
| State complete but worker excludes job | Compare requested tier, installed profile, quota, Git, files, publication access, owner consent, local-only placement, write locks, pending claims, update hold and retry time. | Share effective eligibility between worker and diagnostics. Explain each exclusion and wake on release. Never silently relax placement or tier. | Scheduling · [407](issues/407-draining-worker-capacity.md) · [eligibility](../backend/src/Tutti.Node/Scheduling/Eligibility.cs) |
| Eligible worker never claims | Trace scheduling wake, PickNext, rival intent age, stagger timer and slot reservation. Suppress one completion wake while preserving all events. | Wake on eligibility transitions, add bounded reconciliation for missed wakes and expire stale reservations. Preserve arbitration. | Scheduling · [406](issues/406-ready-job-claim.md) · [worker](../backend/src/Tutti.Node/Worker/JobWorker.cs) |
| Claim exists but start is late | Time checkout creation, kept checkout validation, fetch, ref resolution, restore, input bytes and publication checks. Compare cold and warm runs on each OS. | Fix the measured phase. Reuse a validated base only when revision and isolation match. Report deterministic checkout failures before repeating identical work. | Worker · [411](issues/411-workspace-start-delay.md) · [workspaces](../backend/src/Tutti.Node/Workspaces/Workspaces.cs), [inputs](../backend/src/Tutti.Node/Worker/JobInputs.cs) |
| Running with no useful progress | Compare live process, heartbeat, structured activity, quota and retry history. Inject a usage limit and restart at the same point. | Keep checkout progress, move only to a permitted available provider, distinguish quiet work from an orphan and reconcile ownership before retry. | Recovery · [405](issues/405-stale-retry-claims.md), [408](issues/408-offline-cancellation.md) · [job state](../backend/src/Tutti.Node/Ledger/JobState.cs) |
| All ready work is already running | Compute graph width. Compare independent tasks with a serial chain and inspect actual artifact and write dependencies. | Remove accidental ordering, split disjoint work, pass immutable outputs and keep one final integration and publication step. Preserve real prerequisites. | Workflow owner · [dependency rules](specs/L2.md#l2-032-job-dependencies) |

### Controlled reproduction and acceptance

Use a disposable factory, fixed local repository revision, generated input files and a deterministic stub runner that records start and finish. No external publication or real provider spend in fault tests. First compare the same commands in one terminal, on one Tutti node, and on all three nodes. Keep work, verification, model choice for real runs and output hashes equivalent. Separate warm and cold caches. Rotate the submitting node and the worker. Record setup and cleanup outside the timed region consistently.

| Fixture | Change one variable | Required result |
| --- | --- | --- |
| Two no-op steps, second consumes first file | Same node, cross-node, then submitting Mac draining | Match file hashes. A ready peer starts without waiting for the Mac. Isolate replication, dispatch and preparation. |
| Three independent 10 s tasks then one join | One slot per node in the fixture, then real 4/2/8 limits | All three begin concurrently when eligible. Join runs once after the slowest success. Compare with serial and concurrent terminal runs. |
| Three strictly serial tasks | Add two idle nodes | No early start or duplicate execution. Idle slots are expected. |
| Direct-only peer and bulk repair | One-way group loss, then 2% loss, delayed acknowledgements and reconnection separately | New jobs and completions reach capable peers, durable gaps shrink after recovery and no local-only event crosses nodes. |
| Slow or failed checkout | Warm, cold, unavailable ref, file transfer delay and interrupted restore | Correct phase and failure cause are visible. Respect retry deadline. Preserve existing changes and isolation. |
| Worker disruption | Quota exhaustion, normal drain, explicit immediate restart, cancellation while offline, late completion | Normal drain interrupts zero jobs. After interruption reconcile one valid owner and one terminal result. No double publication or retry after confirmed cancellation. |

**Release gates.** Run at least 100 measured warm handoffs per topology after warm-up, 20 cold trials per OS and 30 seeded repetitions of each fault. Report all observations, including timeouts. These sample counts and the comparative budgets below are proposed gates.

- Apply [L2-050](specs/L2.md#l2-050-latency-targets) on the healthy fixture. Target p95 visibility within 1 s and start within 2 s of an eligible slot opening. Keep the full claim-to-start interval visible even when checkout dominates. Report cold runs separately.
- For the three-task fixture, target completion within 2 s of the parallel terminal baseline plus the measured join work. On the serial fixture report extra wall time per edge. On representative real workflows target median elapsed time within 10% of matched terminal runs across at least ten paired runs, with the same success and verification criteria.
- Meet [L2-017](specs/L2.md#l2-017-anti-entropy-reconciliation) for a lost creation and the 500-event reconnect case. For the larger replay show continued durable advancement and bounded retransmission. Treat continuous disconnection as unavailable, never as successful recovery.
- Require zero lost results, duplicate external effects, invalid dependency starts, cross-scope leaks or unexplained eligible waits over 5 s on healthy runs. A faster result that omits validation fails.

## Delivery order and rollback

1. **Instrument first.** Complete [409](issues/409-dispatch-timing.md). Capture one healthy and one slow trace before changing behavior. Keep a failing deterministic replay for each confirmed cause.
2. **Restore dispatch.** Run [412](issues/412-direct-only-delivery.md) and [404](issues/404-ledger-repair-progress.md) against the same fixture. In parallel test [406](issues/406-ready-job-claim.md) with delivery guaranteed. Land the smallest proven repair first and repeat the baseline before stacking changes.
3. **Reduce startup and recovery time.** Use [411](issues/411-workspace-start-delay.md) for the 155 s gap. Address [405](issues/405-stale-retry-claims.md), [407](issues/407-draining-worker-capacity.md) and [408](issues/408-offline-cancellation.md) against replayed attempts. Revisit workflow decomposition only after quantifying available parallel work.
4. **Verify on the factory.** Follow the [definition of done](definition-of-done.md) for each software slice. Run failing acceptance tests first, then targeted suites, `npm test`, `npm run bench` and the matrix above. Use a mixed-version test before enabling a new delivery path. Drain normally between deployments. Pilot one low-risk workflow, then observe a full three-node queue cycle.
5. **Roll back on regression.** Disable the changed path or revert its isolated commit if ownership diverges, a result is lost, transfer load grows without progress or p95 worsens against the control. Preserve ledgers, workspaces and evidence. Never force a redeploy, clear history, resubmit a live job or enable automatic lease expiry as a diagnostic shortcut.
6. **Close with evidence.** Attach before/after timelines, fixture seeds, paired terminal timings, attempt counts and final output hashes to [410](issues/410-factory-coordination.md). A supported root cause must reproduce the delay, disappear with the isolated fix and return when the fault is reintroduced against the old build. Record remaining unknowns explicitly.

## Investigation result · 30 December UTC

[413](issues/413-workflow-input-replication.md) identified a deterministic admission failure. Both peers requested Mac sequence 40125 even after one acknowledged a complete transfer. It was the first creation in that gap containing `inputsFrom`. WorkflowProgress sets this field internally. The receiving node round-tripped the entire draft through a public parser that forbids the field. Replaying the 33 creation records from that point through the validator rejected all 18 file consumers, including audit 41479 and implementation 41486. The other 15 passed. With separate typed validation all 33 passed. This explains how eligible peers could remain idle while the originating node ran file-dependent steps. Sender-only upgrades cannot fix an old receiver.

The 155-second startup interval included four logged failures fetching the same input. The configured retry waits alone total 110 seconds. [411](issues/411-workspace-start-delay.md) uses a verified local replica first. No evidence establishes that this particular file was cached at the time. Check the new phase logs on subsequent runs.

### Validation on 30 December

Run `TUTTI_BENCH_STEP_DELAY_MS=5 npm run bench -- Warm_handoffs` from the repository root. The benchmark writes the raw samples under `backend/bench-results`. The network seed is 410, simulated latency is 1 ms and clock resolution is 20 ms. Visibility is measured from acceptance to the last node’s first observation. Handoff is measured from the parent’s completion to the dependent job’s start. Each configuration runs one warm-up, 101 serial jobs, three ten-second jobs and one 100 ms join. Each of the 106 jobs must start once, succeed and return the expected text on every node.

| Configuration | Edges | Median ms | p95 ms | Max ms | Visibility p95 ms | Wave with join, s |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| One node, one slot | 100 | 0 | 20 | 20 | 0 | 30.120 |
| Three nodes, 4/2/8 slots | 100 | 320 | 340 | 340 | 20 | 10.740 |
| Three nodes, one slot each | 100 | 320 | 320 | 340 | 20 | 10.740 |
| Three nodes, one-way multicast loss | 100 | 320 | 320 | 340 | 20 | 10.820 |

The wall-clock control ran three copies of `sh -c 'sleep 10 && printf done'` locally. Parallel execution took 10.007 s and serial execution took 30.076 s. Concatenating the three outputs produced SHA-256 `c1de9aff3526170080391c9819120c91931e8eb58ecb08479602ddb2d659acf0` in both cases. The table uses simulated time and a stub agent. These controls estimate scheduler overhead only. In a separate experiment, suppressing all multicast in both directions prevented the mesh from staying online for the 60 s discovery window. Zero jobs started. That case remains unavailable and is excluded from the healthy percentiles.

The isolated receiver admitted all 929 stored event rows from Mac sequence 40125 onward, excluding regenerated heartbeat ranges. The old parser rejected 18 of 33 creation drafts. To check live repair, compare `localContiguous` with a fresh `peerReceipts` entry per online peer in the owner diagnostics. The peer supplies its own contiguous sequence. Missing or old evidence is inconclusive. The separate `sync` list describes inbound repair.

[421](issues/421-deploy-lock-inheritance.md) explains the Mac version lag. A compiler retained the deploy lock for over eleven minutes. Graceful compiler shutdown released it. The queued update installed 0.1.331 and the next two checks recognized the installed commit. No lock file was removed.

The existing 32-node latency benchmark also passed with 1,000 jobs, 1 ms latency and 2% loss. The p95 for visibility was 80 ms and acceptance to start was 379.459 ms. Intent to claim took 300 ms at p95. On these warm fixtures the arbitration window accounts for most of the remaining serial handoff time. Keep the safety window until a shorter alternative demonstrates correct ownership under loss.

### Live confirmation at 00:45 UTC

On 30 December, the Mac running 0.1.332 reported a contiguous local sequence of **42758**. At 00:45:08 and 00:45:14, both online Windows workers running 0.1.331 advertised the same 42758 for the Mac origin. Their observations were less than two seconds old. The Mac had no pending inbound range. Both receivers had advanced past the original 40125 gap, including the audit and implementation events. This confirms ledger convergence for that origin. It cannot establish when the earlier attempts would have run. The 46-job board had 42 successes, two cancellations and two failures, with no active work. No live job was resubmitted.

In a disposable test checkout, the following acceptance cases ran with simulated network seeds 410 through 439 and latency of `new Random(seed).Next(1, 6)` ms. The original assertions were retained.

| Fault | Required observation | Passed |
| --- | --- | ---: |
| One-way multicast loss | Creation and dependency release within one second each | 30/30 |
| Reconnect after 500 missed events | Ledger matches within ten seconds and the origin sees the returning peer’s digest | 30/30 |
| Cancellation during partition | Pending until communication returns, single confirmation within seven seconds of reconnection | 30/30 |

**Remaining limits.** The historical receiver logs were unavailable. The trials cover three faults, not every combination in the proposed matrix. Cold-cache runs on each OS and ten paired real provider workflows still need controlled fixtures and access to both Windows hosts. Keep [410](issues/410-factory-coordination.md) open for that evidence. A healthy ledger and fast simulated dispatch do not establish real provider speed.

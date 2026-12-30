# Execution placement (Default, Locally, Externally, By computer name)

## Overview

The owner can choose where a job or workflow runs using four options:

- **Default** — any eligible computer in the factory (including this one).
- **Locally** (`localOnly: true`) — this Tutti host only; private to this node and excluded from the factory mesh (L2-260).
- **Externally** (`externalOnly: true`) — any eligible computer in the factory except the originating computer (`CreatedBy`); replicated normally on the factory ledger so peers can claim, run, stream output, and replicate artifacts (L2-346).

- **By computer name** adds `targetComputer: {nodeId, name}` to externalOnly. The selector reads the peers store and retains a saved offline choice. A name is display text. The ID determines deduplication and placement across retries, schedules and nested jobs. Reject incompatible targets before dispatch.

The parser and workflow planner attach a required `computer:<nodeId in N format>` capability. Each updated worker advertises only its own ID. Older workers lack the capability and cannot take the job. Filter readiness and waiting candidates by ID before checking capacity. A missing target stays queued.

The host still belongs to its factory and runs other factory work. A browser connected from another device controls the same host.

## Description

Job drafts, job templates, and workflow definitions accept two mutually exclusive optional booleans: `localOnly` and `externalOnly`. Omission means **Default** (any eligible factory node). Setting both to `true` is rejected with `400 Bad Request`. Both fields carry `JsonIgnoreCondition.WhenWritingDefault` so ordinary drafts remain byte-compatible with existing peers.

The CLI sets the same flags for `tutti submit --local-only` and `tutti submit --external-only`, rejecting both together. The workflow editor passes the same definition to readiness (`POST /api/diagnostics/preview`), launch, the wizard, and schedules. Copies and retries retain the original draft's scope. Follow-ups from `localOnly` jobs are locked to **Locally**; follow-ups from `externalOnly` jobs pre-fill **Externally** (editable).

Generators, corrections, repairs, issue reviews, and nested child runs propagate the parent scope. Nested workflows reject conflicting `LocalOnly` vs `ExternalOnly` parent/child scopes so a private workflow can never leak onto the factory network. A shared or external job cannot name a local dependency because its ID and result would cross the boundary. Deduplication includes placement (`local`, `external`, or default).

For **Externally** work, events use normal positive factory sequences (`>= 1`) and replicate to peers. `JobWorker.Eligible` excludes any job where `job.Draft.ExternalOnly && job.CreatedBy == ledger.NodeId`, and `PickNext` excludes `job.CreatedBy` from `ClaimStagger` rivals and `PreferPrevious`. `UnrunnableJobs` and `Waiting.For` filter out `job.CreatedBy` and emit `no-other-computer` (or other-computer variants of `no-computer-accepting`, `missing-capabilities`, `no-agent`, and `all-busy`). `FactoryDiagnostics.Preview` and `QueueForecast` exclude the originating node (`external-only` reason).

SQLite stores both public and private histories in the same transaction as the read model and any workflow or artifact changes. Factory sequence numbers start at 1. Private numbers decrease from −1, which the wire protocol already rejects. The allocator accounts for ranges covered by snapshots. The job's creation event determines the scope of subsequent events. The node clock still orders all events. The worker claims local jobs without peer contention, respecting consent and capacity. Its available slot count still reflects actual load.

The publisher excludes private events. Digests and repair queries expose only positive numbers, including after compaction. The remote gate rejects private drafts, snapshots and writes to local IDs. Announcements omit local job IDs. Peer subscriptions and file requests cannot read local work. Local API access, agent network access and explicitly configured services keep their existing permissions. Leaving the factory clears the ledger as before.

## Requirements

**[L2-260](../../../specs/L2.md#l2-260-this-computer-only) · [L2-346](../../../specs/L2.md#l2-346-run-jobs-and-workflows-locally-externally-or-by-default) · L1-006 · L1-026**

A submission can restrict execution and storage to the Tutti node receiving it (**Locally**), exclude the receiving node so any other eligible factory computer runs it (**Externally**), or leave placement unrestricted (**Default**). Existing agent service, repository and explicit notification settings still apply.

## Diagrams

Only the receiving node sees the private work.

![Context](diagrams/c4-context.png)

The browser uses the existing local API and database.

![Containers](diagrams/c4-container.png)

The worker shares a projection with replication. The latter reads the factory sequence range.

![Components](diagrams/c4-component.png)

The draft carries scope across workflow transitions.

![Classes](diagrams/classes.png)

Submission and completion use the same scope, including artifact commits.

![Submit a local job](diagrams/sequence-submit.png)

The coordinator preserves the choice when it releases more work.

![Run a workflow](diagrams/sequence-workflow.png)

Repair uses the public sequence even after compaction.

![Repair after reconnect](diagrams/sequence-sync.png)

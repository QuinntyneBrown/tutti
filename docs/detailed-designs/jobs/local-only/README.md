# This computer only

## Overview

The owner can choose the Tutti host as the sole destination for a job or workflow. The host still belongs to its factory and runs other factory work. A browser connected from another device controls the same host.

## Description

The job draft and workflow definition accept the optional boolean `localOnly`. Omission means factory. The CLI sets the same flag for `tutti submit --local-only`. The editor passes the same definition to readiness, launch, the wizard and schedules. Copies retain it. The switch affects every step. Generators, corrections and reviewers copy the parent draft's scope. Retries use the original draft. A shared job cannot name a local dependency because its ID and result would cross the boundary. Deduplication includes scope.

SQLite stores both histories in the same transaction as the read model and any workflow or artifact changes. Factory sequence numbers start at 1. Private numbers decrease from −1, which the wire protocol already rejects. The allocator accounts for ranges covered by snapshots. The job's creation event determines the scope of subsequent events. The node clock still orders all events. The worker claims local jobs without peer contention, respecting consent and capacity. Its available slot count still reflects actual load.

The publisher excludes private events. Digests and repair queries expose only positive numbers, including after compaction. The remote gate rejects private drafts, snapshots and writes to local IDs. Announcements omit local job IDs. Peer subscriptions and file requests cannot read local work. Local API access, agent network access and explicitly configured services keep their existing permissions. Leaving the factory clears the ledger as before.

## Requirements

**[L2-260](../../../specs/L2.md#l2-260-this-computer-only) · L1-006**

A submission can restrict execution and storage to the Tutti node receiving it. The restriction covers the factory mesh. Existing agent service, repository and explicit notification settings still apply.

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

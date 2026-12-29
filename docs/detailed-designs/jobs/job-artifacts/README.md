# Job artifacts

## Overview

An artifact is a file that an agent publishes as part of a job. A report can outlive the workspace that produced it. A workflow run brings together files from its cards and generated tasks. Two jobs can each produce a file named `result.json`. The job identifier keeps them separate.

The owner opens a job or run and downloads individual files. A client program can download files from jobs it submitted. A factory peer is another computer in the same factory. When a peer ran the job, the local node requests the file from that peer. The file index stays visible when the peer goes offline.

## Description

`JobWorker` prepares a new directory under the workspace, excludes it from Git, sets `TUTTI_ARTIFACTS_DIR` and tells the agent to copy final deliverables there. The existing answer file still determines the job output. A normal exit can also publish diagnostics on failure. Tutti skips publication after a timeout or cancellation, even if a process returns normally after a stop request.

`ArtifactCollector` accepts up to 32 regular files at the top level, each at most 16 MiB, totaling at most 32 MiB. It checks names and file types before copying, rejects links and duplicate names and checks for the credential patterns that `Redactor` recognizes. A rejected set fails the job before a push. The worker discloses no rejected name or content in the error. The scan recognizes literal secrets, with no attempt to unpack documents or archives.

An `ArtifactInfo` records an opaque ID, display name, byte length and SHA-256 digest. `LocalLedger.RecordBatch` commits `JobCompleted` and the bytes in `job_artifacts` together. Only the descriptors travel with the event to peers. The projected `JobResult` keeps the index through compaction. `LedgerStore.ClearAll` removes the files on factory departure. The workspace janitor never touches the stored bytes. A saved JSON object or array supplies a single virtual `result.json` when no explicit artifacts exist. Its bytes come from stored output, including complete JSON in text results. The original output remains intact. A storage error rolls back both the completion and the files. The worker records a failed job without internal database details.

`OutputFromSummary` marks a text answer copied from the log. It stays visible as job output and never becomes a file. Older standalone text answers identical to their log summary have no record of their source, so Tutti leaves those out. Workflow answers always come from the output file.

`ArtifactEndpoints` serves the list and content at `GET /api/jobs/{id}/artifacts` and `GET /api/jobs/{id}/artifacts/{artifactId}`. The list groups descriptors by job. `LocalSession` verifies the owner and `JobEndpoints.Visible` scopes a client to its own jobs. The owner routes `GET /api/workflows/{id}/artifacts` and `GET /api/workflows/{id}/artifacts/{jobId}/{artifactId}` check actual run membership in `WorkflowStore`, including generated children. The server resolves an ID to a known descriptor before reading bytes. The filename only supplies a label and an attachment header.

The ledger and the mesh retain the file index and the flag identifying log-derived answers. Ordinary API responses, event history including compacted snapshots, status streams and callbacks omit both internal fields. Only the dedicated list routes return the descriptors, after checking access.

`ArtifactStore` reads local content by job and artifact ID. `ArtifactTransfers` requests bounded blocks over the existing factory mesh from the winning producer. Each response belongs to a specific peer and request. Concurrent requests to a peer share its packet budget so the receiver can keep processing job updates. The producer reads the requested range using a SQLite blob handle. The receiver verifies length and digest before starting an HTTP attachment. A timeout, offline producer or invalid content returns an error without a partial file. A retry starts a fresh request. A missing file returns 404. Downloads forbid caching and content sniffing.

### Download pacing

Each receiving node shares one queue per producing peer across all active file downloads. A download takes a turn for a single block, then yields to other files. Different producers progress independently. The receiver waits for the time needed to replenish the last block's packet budget before sending the next request. Compute that time from the block length, response header and control packets at 90% of the existing per-source rate. Measure from the completed exchange so a slow reply cannot consume the delay scheduled for the next block.

The ten-second block deadline covers waiting for a turn, pacing and the exchange. Cancelled callers leave the queue without consuming another caller's turn. Release the turn and remove the pending request on every exit. An idle queue expires once its cooldown ends. Preserve the four-download limit and verify bytes before sending a response.

### Browser behavior

The Angular `ArtifactList` presents the same list above job output and the run graph. A change in the set of completed jobs triggers a refresh. A list error leaves the rest of the page usable. A download disables only its button, keeps focus on the page and reports a failure beside the affected file. The browser receives a temporary object URL for the verified file. The component revokes that URL after the browser starts the download.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| `L2-096` | `L1-027` | A worker collects only files the agent explicitly publishes in a fresh directory named by `TUTTI_ARTIFACTS_DIR`. Store the bytes with the producing job on the executing computer. Preserve the existing output contract in L2-065. Replicate the file index with the job. Transfer file content on demand. |
| `L2-097` | `L1-027` | Use each job's files in both views. Workflow access follows L2-090. Client access follows L2-062. A download must never grant access to arbitrary files on a node. |

## Diagrams

The owner and a client have different scopes. The agent publishes on the computer running the job.

![C4 context for job artifacts](diagrams/c4-context.png)

The producer keeps the bytes. Both nodes hold the job index.

![C4 container for job artifacts](diagrams/c4-container.png)

Collection and download share the job identity. The read path checks scope before it contacts a producer.

![C4 component for job artifacts](diagrams/c4-component.png)

The descriptor in the job result names a separate byte record on the producer.

![Class for job artifacts](diagrams/class.png)

The worker publishes a complete set on normal exit. Validation failures produce a failed job and leave no partial set.

![Sequence publish for job artifacts](diagrams/sequence-publish.png)

A file download repeats the access check even if the list request succeeded. The response starts after verification.

![Sequence download for job artifacts](diagrams/sequence-download.png)

## Independent files (L2-324 AC1)

An owner sends raw bytes with a filename in the query. A bounded reader scans overlapping text windows, computes SHA-256 and writes a private temporary file beside the database. Publish the content under a random version ID before committing metadata. Never resolve a path from a supplied filename. A metadata edit retains the version, replacement appends a version, and deletion hides every version before cleanup. The catalog keeps a deletion marker for offline peers.

```mermaid
sequenceDiagram
 Owner->>ArtifactLibrary: upload bytes
 ArtifactLibrary->>Disk: validate and atomically rename
 ArtifactLibrary->>SQLite: commit revision
 SQLite-->>Owner: opaque ID and version
```

### Replica protocol (L2-324 AC2)

Use the authenticated artifact exchange with an empty job ID. An empty version requests a page of shared revision descriptors. A specific version requests one bounded block. Local-only entries are excluded in both paths. Peers merge updates by timestamp, retaining deletion markers. The lowest online node ID other than the producer pulls a backup copy. Other peers may cache on demand. Verify the digest in a temporary file before renaming. Recheck membership and deletion on completion.

```mermaid
sequenceDiagram
 Replica->>Peer: Request shared index page
 Peer-->>Replica: Versions and deletion markers
 loop Each missing block
 Replica->>Peer: Request version at offset
 Peer-->>Replica: Up to 128000 bytes
 end
 Replica->>Replica: Verify digest and publish
```

### Factory URL (L2-324 AC3)

The owner opens `/artifacts/{id}/content` on the local Tutti origin. The same path works on each factory computer. Use the browser session and the same attachment response as the API. A version query pins bytes. A missing replica triggers a verified pull, with 503 on unavailability and 404 after deletion. The owner route rejects client tokens. Existing job routes retain their narrower client scopes.

### Library page (L2-324 AC4)

Use the guarded lazy route at /artifacts. Search and filters drive a paginated GET. Inline details keep the current list visible. Render only bounded text as escaped text and raster previews as data URLs. Send raw file bodies with the session CSRF header. Aborting the upload cancels the request. Reload metadata after changes and retain errors until retry.

```mermaid
sequenceDiagram
 Owner->>Library: Search or filter
 Library->>API: GET /api/artifacts
 API-->>Library: Rows and total
 Owner->>Library: Open row and confirm action
 Library->>API: PATCH, PUT or DELETE
 Library->>API: Refresh results
```

### Workflow revisions (400, L2-324 AC5)

Superseding the original size limits above, default to 1 GiB per file and 2 GiB per set. Stage files with bounded reads from checked handles and scan before completion. The first library version ID equals the job artifact ID. Write its descriptor in the job completion transaction. Keep the existing SQLite transport for small publications to support older peers and import legacy rows by digest. Never use the current editable revision as a job input. A deletion marker takes precedence over the legacy download.

```mermaid
sequenceDiagram
 Agent->>Collector: Publish complete files
 Collector->>Library: Stage and validate
 Library->>Ledger: Commit descriptors with completion
 Worker->>Library: Resolve original version
 Library-->>Worker: Verified read-only input and pinned link
```

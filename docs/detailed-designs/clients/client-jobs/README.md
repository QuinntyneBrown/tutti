# Client jobs

## Overview

A client program sends jobs to the same `POST /api/jobs` the Tutti app uses, with its token instead of a session. The node writes the client into `JobCreated`, so every computer in the factory knows which client sent each job. A client sees and finds again only the jobs it sent. The Tutti app still sees and controls every job.

- **client**: the token that signed the request in (L2-060). A job records the token's ID, its name at that moment and its kind.
- **kind**: `web` when the token has at least one allowed web origin (issue 117), otherwise `cli`.
- **sender**: the client that sent a job, or the Tutti app for a job with no client.

## Description

- **`JobClient`** (`backend/src/Tutti.Node/Jobs/JobClient.cs`) is `{ id, name, kind }`. It sits on `JobCreated.Client` and on `JobState.Client`; a job from the UI has none, and the API leaves the field out. The name is copied, so renaming or revoking the token later changes no job.
- **Replication**: the client travels inside `JobCreated`, so it reaches peers with no new message. `RemoteEventGate` refuses a peer's `JobCreated` or `JobSnapshot` whose client has an empty ID, a name that is not 1-64 characters, or an unknown kind. A node that predates clients ignores the field.
- **Storage**: a migration adds `jobs.client_id` with the index `ix_jobs_client (client_id, created_hlc)`. The projection writes it from `JobState.Client`. Jobs from before the migration have none, which is right: only clients made after it can have sent jobs.
- **`JobEndpoints`**:
  - `POST /api/jobs` builds the `JobClient` from the signed-in client and passes it to `JobSubmission.Submit`.
  - `GET /api/jobs` adds the client to the `JobQuery`, so a client gets only its jobs, with the same `status`, `kind`, `node`, `q`, `limit` and `cursor`, and a `total` that counts only its jobs. The scope never comes from the query string.
  - `GET /api/jobs/{id}` and `GET /api/jobs/{id}/events` answer `404` "There is no job <id>." for a job the client did not send, the same answer as for a job that doesn't exist. `Visible(context, job)` decides: the UI sees every job, a client only its own.
- **`JobSubmission.Submit(draft, retryOf, client)`**:
  - Each `dependsOn` must name a job that exists and, for a client, one it sent. Otherwise the answer is `400` `unknown-dependency` "There is no job <id>.", so a client cannot learn that other jobs exist.
  - The dedup identity (`DedupIdentity.Of(draft, clientId)`) puts `client` and the client's ID before the usual parts, so two clients posting the same draft get a job each, and a client posting it again gets its own job back with `deduplicated: true`. A UI job's identity is unchanged, so stored identities need no rehash.
- **`ClientRoutes`** now allows `POST /api/jobs`, `GET /api/jobs`, `GET /api/jobs/{id}` and `GET /api/jobs/{id}/events`. `POST /api/jobs/{id}/retry` stays an owner route (`403`). Cancel comes with issue 104, and the output with 102. Issue 123 adds `GET /api/jobs/{id}/output` for the client's own jobs, for `tutti follow`.
- **Limits**: the Jobs page shows the client with issue 099. A client's own event stream comes with issue 108.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-062`](../../../specs/L2.md#l2-062-clients-submit-jobs-and-see-only-their-own) | [`L1-020`](../../../specs/L1.md#l1-020-client-programs-and-tokens) | A client submits with its token; `JobCreated` carries `client: { id, name, kind }` to every node; a client lists, reads and depends on only its own jobs; its dedup identity includes its ID; retry stays an owner route. |
| [`L2-020`](../../../specs/L2.md#l2-020-submit-a-job) | [`L1-006`](../../../specs/L1.md#l1-006-job-submission-from-the-ui) | A client submits through the same route, with no CSRF token. |
| [`L2-021`](../../../specs/L2.md#l2-021-deduplicate-active-jobs) | [`L1-006`](../../../specs/L1.md#l1-006-job-submission-from-the-ui) | A client job's dedup identity includes the client's ID. |

## Diagrams

### System context

The client is part of the job, so every computer that holds the job knows who sent it.

![System context — Client jobs](diagrams/c4-context.png)

### Components

Only the endpoints and the submission know about clients; the ledger just carries the field.

![Components — Client jobs](diagrams/c4-component.png)

### Class structure

`JobClient` is copied into the event, so later changes to the token never rewrite history.

![Class structure — Client jobs](diagrams/class.png)

### A client submits a job

Missing and foreign dependencies get the same answer, so a client cannot probe for other jobs.

![A client submits a job — Client jobs](diagrams/sequence-submit.png)

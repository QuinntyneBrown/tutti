# Submit a job

## Overview

A user queues agent work by posting a job draft to the local API of any node. The node must refuse a bad draft with a precise explanation for every field, refuse oversized bodies without reading them, and acknowledge a good draft quickly only after the `JobCreated` event is on disk, so a crash straight after the answer never loses the job.

- **job draft** — what the user asks for: title, prompt, optional repository, optional model tier (`frontier`, `deep-work`, `balanced`, `fast`), required capabilities, priority, dependencies, deduplication key, maximum attempts and push-branch flag
- **problem details** — an RFC 9457 JSON error body; validation errors list each invalid field under `errors`, with an optional `code`

## Description

L2-309 removes classification from drafts, generated tasks and the job projection. Ignore legacy draft metadata during replay. Workflow cards use an optional discriminator for pauses and nested workflows only. Drop the obsolete jobs column and recompute deduplication identities transactionally on upgrade. Skip the legacy list in peer announcements to retain telemetry offsets. Every git:publish job must pass remote commit verification.


- **Endpoint** (`backend/src/Tutti.Node/Api/JobEndpoints.cs`) — `POST /api/jobs`, behind the local API protection (session cookie, CSRF token, Origin). It answers `503` while storage is unhealthy, `413` for a body over 128 KiB, `400` with problem details for an invalid draft, and `202 Accepted` with `{ jobId, status, deduplicated }` and `Location: /api/jobs/{jobId}` otherwise.
- **`JsonBody.ReadAsync`** — sets the server's maximum request body size to 128 KiB where it can, refuses a larger `Content-Length` before reading, and reads through a counting stream that stops at the limit, so chunked bodies are refused too.
- **`JobDraftParser`** (`backend/src/Tutti.Node/Jobs/JobDraftParser.cs`) — walks the JSON object by hand rather than deserializing it, so every problem is reported at once: unknown properties (also inside `repository`), required `title` (1-200) and `prompt` (1-65,536), optional `modelTier` (`frontier`, `deep-work`, `balanced`, `fast`; omitted from serialized `JobDraft` JSON when null for mixed-version peer compatibility, L2-312 AC1), lower-case enum values, `repository.url` (at most 2048, `https://`, `ssh://` or `git@host:path`; any other scheme adds the code `repository-url-scheme`), `repository.ref` (at most 255), up to 16 capabilities matching `^[a-z0-9][a-z0-9:._-]{0,63}$`, up to 32 job IDs in `dependsOn`, `dedupKey` (at most 128), `maxAttempts` 1-5 (default 3), boolean `pushBranch` and optional `timeLimitSeconds`, a whole number from 60 to 14,400 (L2-064: text such as `"10m"` or a fraction is refused with an error keyed `timeLimitSeconds`). Item errors are keyed like `requiredCapabilities[0]`. `Validate(JobDraft)` applies the same rules to drafts from peers (L2-046).
- **`JobSubmission`** — records `JobCreated` through `LocalLedger`, which commits it with `synchronous = FULL` before returning; the endpoint answers only after that. Submissions are serialized so later checks (deduplication, slice 013) see each other.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-020`](../../../../docs/specs/L2.md#l2-020-submit-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | `POST /api/jobs` accepts a JSON draft: `title` (1-200 characters), `prompt` (1-65,536 characters), optional `repository` (`{ url, ref }` with an `https://` or `ssh://` / `git@` URL of at most 2048 characters and a ref of at most 255 characters), `requiredCapabilities` (0-16 tags matching `^[a-z0-9][a-z0-9:._-]{0,63}$`), `priority` (`low`, `normal` or `high`; default `normal`), `dependsOn` (0-32 job IDs), optional `dedupKey` (at most 128 characters), `maxAttempts` (1-5; default 3) and `pushBranch` (boolean; default false). Deserialization is strict: unknown properties are rejected. |
| [`L2-018`](../../../../docs/specs/L2.md#l2-018-local-durable-storage) | [`L1-005`](../../../../docs/specs/L1.md#l1-005-replicated-job-ledger) | Each node stores its ledger, its own sequence counter, its node identity and its settings in SQLite (WAL mode), in the operating system's per-user application-data folder. An event is written to disk before it is multicast or acknowledged. |
| [`L2-312`](../../../../docs/specs/L2.md#l2-312-select-a-model-tier-on-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-from-the-ui) | `POST /api/jobs` and standalone schedules accept optional `modelTier` (`frontier`, `deep-work`, `balanced`, `fast`), persist it on `JobDraft`, preserve it on retry, and include it in deduplication when set. |

## Diagrams

### System context

The user's browser posts drafts to the node on the same computer.

![System context — Submit a job](diagrams/c4-context.png)

### Containers

The API validates, the ledger stores.

![Containers — Submit a job](diagrams/c4-container.png)

### Components

Body limit, parser and submission run in order; only a valid draft reaches the ledger.

![Components — Submit a job](diagrams/c4-component.png)

### Class structure

The parser returns either a draft or the full set of errors.

![Class structure — Submit a job](diagrams/class.png)

### Submit a valid draft

The `202` is sent only after the event is committed (L2-018 AC1).

![Submit a valid draft — Submit a job](diagrams/sequence-submit.png)

### Refuse an invalid draft

Every invalid field is listed and nothing is written (L2-020 AC2, AC4).

![Refuse an invalid draft — Submit a job](diagrams/sequence-invalid.png)

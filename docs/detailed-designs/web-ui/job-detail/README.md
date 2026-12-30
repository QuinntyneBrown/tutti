# Job page

## Overview

Selecting a job row, or opening `/jobs/:id` from a link or a toast, opens the job's own page (issue 099). It follows the Magic Patterns Job Detail screen of the Tutti App design: an app bar that leads back to **Jobs**, the status, priority and short id above the title with **Cancel job** or **Retry** beside it, the status track, then a 20rem column of facts (who sent it, computer, time, attempt, repository, what it needs, what it runs after and what waits on it, the result), the prompt and the history, beside the boxed output from 992 px. **Jobs** goes back to `/jobs` with the board's filters as they were. An unknown id shows "Job not found" on the page itself. It replaced the job detail drawer.

- **detail state** — `idle`, `loading`, `ready`, `not-found` or `error`, kept by `JobDetailStore`
- **history** — the job's ledger events from `GET /api/jobs/{id}/events` (L2-053), heartbeats left out
- **sender** — the client that sent the job (`client`: id, name, `cli` or `web`), or none for a job queued in the Tutti app (L2-063)
- **scope** — the `job:<id>` key the real-time stream sends when the job changes (L2-034)

## Description

- **Route** — `/jobs/:id` is a top-level lazy route (`loadComponent`, its own chunk, L2-052) guarded by `memberGuard`, placed before the factory page's route so the page is not drawn under the factory layout. The router binds `id` to the component input (`withComponentInputBinding`). `App` hides its top bar on this route (`ownBar`), as on Settings.
- **`JobDetailStore`** (`src/app/core/job-detail-store.ts`) — `open(id)` resets the state to `loading` and fetches `GET /api/jobs/{id}` and `GET /api/jobs/{id}/events` together. A `404` sets `not-found`; any other failure sets `error` (or keeps `ready` when a job is already shown). On success it opens the output stream `GET /api/jobs/{id}/output` (see [Output log and local output stream](../../output/local-output/README.md)): `snapshot` replaces the lines, `output` appends them, `end` closes the stream, and an ended stream is opened again when the job is seen `Running`. A `generation` counter drops answers for a job that is no longer open. When `RealtimeEvents.changes` contains `job:<id>`, it reloads. `close()` clears everything; the page calls it when it is destroyed.
- **`JobDetail`** (`src/app/jobs/job-detail/`) — the page, inside `tutti-page-layout` (`backLabel` "Jobs", `backHref` built from `/jobs` with the current query string, the factory name from `FactoryStore`). The eyebrow holds `tutti-status-label` (`Cancelling…` while a cancel is pending), `tutti-priority-tag` and "job <8 chars>"; the head holds the `h1` and the actions. The facts column is a `tutti-description-list` of `tutti-fact` rows under an `h2` "Job" (Repository as below), a `<details>` prompt and an `h2` "History"; the output is `tutti-output-log` with `boxed` and `headingLevel` 2 ("Live output · Streaming from …" while running, "Output · From … · n lines" after), classifying each line via `outputLineTone` into `strong`, `ok`, `failed` or `default` (L2-038 AC7). Opened from a link, the page loads the job list (for dependency titles) and the peers (for computer names) if they are not loaded yet. A plain click on **Jobs** navigates in the app; a click with a modifier key follows the link.
- **Model tier and resolved model (L2-312 AC6)** — when `draft.modelTier` is set, the Job facts list shows a **Model tier** row with the human-readable tier name (**Frontier**, **Deep Work**, **Balanced**, or **Fast**). When `run.model` is reported, a mono **Model** row displays `<agent> · <model>` (or `<model>` if no agent name is set). Legacy jobs without those fields omit both rows cleanly.
- **Repository (L2-038 AC6, L2-308)** — shown when the job has a repository field or a `targetRepository`. With a target it is a link to `https://github.com/owner/name` that opens in a new tab (`rel="noopener noreferrer"`), followed by ` @ ref` only when the field is set. A field on another host reads `owner/repo @ ref` via `repositoryLabelOf`, unlinked. The field's address is the `title`, with any user name and password removed (`withoutCredentials`).
- **`TargetRepository`** (`backend/src/Tutti.Node/Jobs/TargetRepository.cs`) — `GET /api/jobs/{id}` sets `targetRepository` for the owner, beside `waiting` and `nodeName`; it is never written to the ledger. A set field decides alone: `owner/name` when its host is `github.com`, else nothing. Otherwise it collects candidates from the prompt: GitHub addresses, and absolute or `~/` paths that lie in a git checkout. A path is read only when the job ran here (`node`), or has no node and was created here. UNC paths are skipped, so a prompt can't make the node reach over the network. It walks up from the path to the nearest `.git`, stopping before the home folder, follows the `gitdir` file of a worktree, and reads `config` directly without starting `git`. It takes `origin`, else the only remote. A checkout without a GitHub remote counts as a different repository. One distinct candidate, ignoring case, is the answer; none or several give nothing. Only the owner and name, each matched against GitHub's characters, ever leave it.
- **Sent by (L2-063)** — the first fact. A client job shows a terminal icon (command line) or an app window icon (web app), the client's name as it was when the job was sent, and " · command line" or " · web app", which drops to a second line when it does not fit. A job queued in the Tutti app reads "Tutti app on <computer that queued it>".
- **States** — loading shows `tutti-skeleton` rows with `aria-busy` under a hidden `h1` "Loading job…"; error shows "Couldn't load this job" (`h1`, `role=alert`) with **Try again**; a failed job leads with "Failed on attempt n of m · the agent exited with code c."; a cancelled job with its reason.
- **Output schema (L2-066)** — the output and the Output schema section share the wide column (`.job-detail__side`, 40 px apart). `tutti-schema-check` takes a state computed from the job: `none` without `draft.output.schema`; `mismatched` when `result.outputErrors` has items (the reasons are their `message`s); `matched` for a `Succeeded` job; `unchecked` for a `Failed` or `Cancelled` job without errors; else `waiting`. The schema is named by its `title`, or "the schema". A job that failed with exit code 0 leads with its summary ("Failed on attempt 1 of 3 · the output does not match the schema."), not "exited with code 0", and its history reads "Failed · the output does not match the schema". The Jobs row adds "output didn't match schema" to the note when the summary has `outputMismatched`.
- **Key (L2-068)** — after Sent by, a client job sent with an `Idempotency-Key` shows the key in mono and, when it arrived more than once, "Received 2× at <time> and <time> · one job"; the page then leads with the info message "Sent 2 times, kept as one job." ([design](../../jobs/idempotency/README.md)).
- **Job not found (AC4)** — the page shows `tutti-error-page` "Job not found" with **Back to jobs** (`routerLink="/jobs"`) while `JobDetailStore.state()` is `not-found`.
- **Cancel and Retry (AC3, AC5)** — secondary buttons beside the title, shown only when the status allows them, so a `Succeeded` job never shows either. **Cancel job** and its dialog are described in [Cancel jobs across the factory](../../lifecycle/cancel/README.md); **Retry** is described in [Retry failed and cancelled jobs](../../lifecycle/retry/README.md).

- **Send message to running job (L2-340)** — while a job is `Running`, the owner can send a redacted message (up to 4,000 characters) via `POST /api/jobs/{id}/messages`. Messages travel as replicated `JobMessageSent` / `JobMessageHandled` ledger events, deduplicated by `messageId`, and count as owner interventions (`InterventionKinds.Message`) in the run score (L2-269). When a waiting message arrives for a running job (and publication is not already underway), the worker stops the current agent turn without consuming an attempt, records `JobMessageHandled("delivered")`, and resumes the session in the same checkout (Claude Code / Codex) or starts a new session with L2-274 checkout notes (other agents). Messages for a job that ended meanwhile transition to `too-late` and start nothing. Pending messages survive restarts. The UI explains beforehand that the running command will stop, and lists each message with timestamp and status (`Waiting`, `Delivered`, `Too late`).

![Send a message to a running job](diagrams/sequence-message-job.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-038`](../../../../docs/specs/L2.md#l2-038-job-detail-drawer) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | `/jobs/:id` is the job's own page, with a **Jobs** link back to the board as it was. It shows the job's status and title, its status track, who sent it, the draft fields, the computer and attempt history, timestamps, dependencies, the result, and a live output panel. **Cancel job** and **Retry** appear only when the status allows them. |
| [`L2-308`](../../../../docs/specs/L2.md#l2-308-target-repository-on-the-job-page) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The page names the job's target repository on GitHub and links to it, without credentials. |
| [`L2-312`](../../../../docs/specs/L2.md#l2-312-select-a-model-tier-on-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-and-lifecycle) | AC6. Displays requested **Model tier** label and resolved provider/model (`<agent> · <model>`) when present while omitting them on legacy jobs. |
| [`L2-063`](../../../../docs/specs/L2.md#l2-063-show-which-client-sent-each-job) | [`L1-020`](../../../../docs/specs/L1.md) | The job's page says whether a command line, a web app or the Tutti app sent it, and names the client as it was when the job was sent. |
| [`L2-066`](../../../../docs/specs/L2.md#l2-066-json-output-that-matches-a-schema) | [`L1-021`](../../../../docs/specs/L1.md) | The **Output schema** section names the schema and says whether the output matched it, listing each reason it didn't; the Jobs row reads "output didn't match schema". |
| [`L2-053`](../../../../docs/specs/L2.md#l2-053-structured-logs-and-job-audit) | [`L1-017`](../../../../docs/specs/L1.md) | The job detail API returns the job's full event history, with the origin node and time of each event; the page lists it. |
| [`L2-055`](../../../../docs/specs/L2.md#l2-055-responsive-layout) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The facts and the output sit side by side from 992 px and stack under it; the page never scrolls sideways from 320 px to 2560 px. |
| [`L2-340`](../../../../docs/specs/L2.md#l2-340-send-a-message-to-a-running-job) | [`L1-026`](../../../../docs/specs/L1.md#l1-026-workflows) | Send owner-only, redacted, idempotent messages to a running job across the factory without consuming an attempt or changing repo/branch/access/checks. |

## Diagrams

### System context

The person opens a job from the board, a toast or a link.

![System context — Job page](diagrams/c4-context.png)

### Containers

The page is a lazy chunk; the event stream tells it when to reload.

![Containers — Job page](diagrams/c4-container.png)

### Components

The page reads the store and names computers, dependencies and the factory from the other stores.

![Components — Job page](diagrams/c4-component.png)

### Classes

One store holds the open job; the component derives every fact from signals.

![Classes — Job page](diagrams/class.png)

### Open a job

A 404 shows "Job not found" on the page; a 200 draws the job and starts reading output. **Jobs** goes back with the filters.

![Open a job — Job page](diagrams/sequence.png)

## Notes

- Live output (L2-038 AC1, AC2) came with slices 062 and 063; Cancel (AC5) with 054 ([design](../../lifecycle/cancel/README.md)); Retry with 055 ([design](../../lifecycle/retry/README.md)); the page and Sent by with 099.
- The earlier scheme `/?job=<id>` was replaced by `/jobs/:id`, as in L2-038; the drawer gave way to the page in issue 099, following Magic Patterns' Job Detail screen.
- The Job Detail screen's Output schema section came with issue 103 ([design](../../jobs/job-output/README.md)); its Callback section comes with issue 111. History is kept, under the prompt (L2-053), although the screen has none.
- Mocks: `docs/mocks/pages/job` (default, web-app, from-app, loading, empty, error, succeeded, job-failed, schema-mismatch, busy, cancelling, failed, unrunnable, not-found). Design system: `page-layout`, `status-track`, `description-list`, `output-log` (boxed), `schema-check`, `error-page`.

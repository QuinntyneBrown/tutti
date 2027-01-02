# Build and run a visual workflow

## Overview

A workflow describes work as a set of job cards. An arrow from one card to another makes the second job wait for the first. Several arrows can leave a card, so a test and a review can start together after an implementation. A run is one execution of the graph. Its jobs appear on the usual board.

## Description

**Editor.** The factory bar opens the member route `/workflows`. The owner starts at `/workflows/new` with one job. WorkflowPage holds draft signals and the selected card. WorkflowCanvas draws cards and directed SVG paths on a scrollable grid. Pointer capture keeps movement continuous. A port starts a link, and choosing a target completes it. The Runs after checkboxes edit the same graph. Arrows move a focused card. Arrange groups jobs by dependency depth. Selection and positions never change execution order. The inspector stacks below the canvas on narrow screens.

**Automatic fields.** JobMetadataGenerator reads the existing manual preferences. On Run workflow the page validates the visible fields and locks edits. A single local Prompt API request summarizes the set of prompts and returns only requested metadata. An unavailable model, failure, timeout or invalid field falls back to an excerpt or local classification. The page identifies the source. The job prompts themselves remain unchanged.

**Submission.** The owner posts a request ID and definition to `/api/workflows`. WorkflowEndpoints uses RequireOwner, the existing CSRF check and a 1 MiB limit. WorkflowService validates the complete graph before dispatch. IDs are positive and unique. Every predecessor exists. A topological sort rejects cycles. The job draft parser checks each title, prompt and optional repository. Optional `modelTier` (`frontier`, `deep-work`, `balanced`, `fast`) is validated on the workflow definition and job/loop cards (rejected on pause and workflow cards) and stamped onto planned job drafts using `card.ModelTier ?? workflow.ModelTier` (L2-313 AC1). Errors leave the draft in place. An identical request ID recovers the run. Reusing it for a different graph returns a conflict.

**Durability.** WorkflowService allocates distinct job IDs and maps each predecessor to its job ID. Each job has its own deduplication key. LocalLedger issues consecutive sequence numbers and LedgerStore saves the workflow record, job events and projections in the same SQLite transaction. Only committed jobs reach workers and peers. The normal dependency reducer handles blocking, success and cancellation. The originating node retains the graph. Leaving the factory clears it with the ledger.

**Follow-up.** The list shows recent runs. `/workflows/:id` reads the stored graph with current job statuses, refreshes active work and links to each job. Use as draft copies the definition into an editable graph with fresh run identity.

### Resume a failed run

One failed step used to end a run for good. **Retry** made a job that the run did not know ([L2-275](../../../specs/L2.md#l2-275-resume-a-failed-run)).

- `WorkflowRecovery.Find` gives every step its set of causes: the failed and owner-cancelled jobs before it. A step runs again when all its causes are chosen.
- A step was cancelled because of others when the ledger's reason starts with `dependency-failed`, or when the run cancelled it before it had a job.
- Steps are named by job ID. That works for cards, generated tasks and nested runs alike, and makes a repeated request harmless: a replaced job is no longer a failed step.
- A step that runs again is an ordinary deferred step with a new ID. `Advance` creates its job, so no second path starts work.
- The whole tree of nested runs changes in one transaction with its events.
- An edited prompt replaces the one in the run's definition. For a repeat, the first run's definition changes too, because the next repeat is made from that.
- `workflow_runs.resumes` keeps the history as JSON.

![Resume a failed run](diagrams/sequence-resume.png)

### When a step fails

One optional step used to cancel everything after it ([L2-276](../../../specs/L2.md#l2-276-what-happens-when-a-step-fails)).

- `Skipped` and `Repairing` are read from the job's status and the card's choice, so nothing extra can disagree with the ledger.
- Since epic 510 a job with failed attempts goes back to the queue and never ends as failed. `Evaluation.Spent` therefore counts the failed attempts in a row from the job's `JobRequeued` events ([L2-359](../../../specs/L2.md#l2-359-go-on-without-a-step-that-may-be-missing)). `WorkflowStore.Get` shows a `continue` step with such a job as `Skipped`, and the job itself goes on.
- `Skipped` is stored with the run when it goes on. From then on it stays, because the later steps didn't have the result.
- A nested run is stuck when only jobs like that could move it on. With `continue` the outer run then goes on without it.
- The ledger cancels jobs that wait for a failed one. So jobs after a step with a choice are created only when that step is done, like jobs after a pause.
- `workflow_runs.watched` marks unfinished runs that have such steps. Only those are looked at again when a job changes.
- A repair is stored in `resumes` with `repair: true`. The step's job is marked too, which limits it to one.
- The notes for the agent go after the `@issue-graph`, `@quality-gate` and checkpoint lines, because Tutti reads those from the start of the prompt.
- Nothing chooses `continue` by itself. Tasks of a reviewed list keep their own rules ([Release reviews automatically](../generated-jobs/README.md#release-reviews-automatically)).

![A step fails for good](diagrams/sequence-step-failure.png)

### Started by a client

Only the owner could start a workflow ([L2-285](../../../specs/L2.md#l2-285-clients-start-saved-workflows)).

- `client_tokens.workflows` lists the template IDs a token may start. It is empty for every token until the owner chooses.
- Clients get routes of their own under `/api/client`. The owner's `/api/workflows` still refuses tokens, so nothing there needs a second check.
- An answer to a client is built from a few named fields. A field added to a run later is not shown to clients by accident.
- A workflow that isn't on the list and one that doesn't exist give the same answer.
- `workflow_run_clients` has one row per run: the client, its name then, the idempotency key and the callback. The row is saved in the transaction that creates the run, so a key can't point to a run that doesn't exist. `(client_id, key)` is unique. An optional `modelTier` on `POST /api/client/workflows/{id}/runs` overrides the template's workflow-level `modelTier` for that run while preserving per-card overrides and participating in the idempotency body hash (L2-313 AC3).
- The callback's secret stays in this computer's database, as for jobs.
- `RunCallbacks` looks every 2 seconds for runs that are over. `CallbackSender` checks the address, signs and posts for jobs and runs alike.
- Repeats of a loop belong to the client of the first run. Only the first run calls back.
- The event stream reads the run once a second and sends it when it changed. Each event has the whole state, so a client that reconnects has missed nothing it needs.

![A client starts a workflow](diagrams/sequence-client-start.png)

### Files from earlier steps

A step got the answers of earlier steps, but not their files ([L2-287](../../../specs/L2.md#l2-287-files-from-earlier-steps)).

- A card's `filesFrom` lists steps from its `after`. `WorkflowProgress` turns it into `inputsFrom` on the job: the IDs of the jobs that published the files. A repair resolves the selected producers again against the current graph and retains the failed job as its checkpoint source. Resume uses the same graph. A repaired producer replaces the failed producer under the same card ID.
- For new runs, WorkflowService checks resolved job prompts that reference `$TUTTI_INPUT_DIR` or `${TUTTI_INPUT_DIR}` and have predecessors. An omitted file selection needs correction before dispatch. An explicit empty array permits checkpoint-only use. This check grants no access and leaves stored histories readable.
- `JobInputs` fills `<checkout>.inputs` before the agent starts, and starts over for each attempt. It is deleted with the checkout.
- Files are fetched as the owner's downloads are, with the same checks and speed limit. A job that runs only on one computer never answers a request for its files.
- Waiting takes a slot, but not the job's time limit.
- Read-only here stops mistakes. An agent runs as the owner, so it could undo it. It is a copy, so the published files stay as they were.
- `input:files` is a capability. Computers with an older Tutti don't have it, so they don't start such a job without its files.

![Give a step its files](diagrams/sequence-input-files.png)

## Studio workflows

The parts above exist to run a business app. The shared [studio workflows](../../../workflows/README.md#photography-studio) use them all ([L2-291](../../../specs/L2.md#l2-291-shared-workflows-for-a-photography-studio)).

- `studio-journeys.mjs` writes the files. The sign-in rules and the way to apply a plan are the same text in each file, so they are written once.
- The studio has no tool server, so agents use its HTTP API, the one its own pages use.
- A first step reads and writes `plan.json`: the exact requests, in order. The owner approves that list. The next step gets the file and sends only those requests. So what was approved is what is sent.
- Each prompt lists the requests its step may send. The tests read the same list. They refuse a change that no approval comes before, and their fake studio refuses a request that is not on the list.
- **This list is an instruction, not a lock.** Every step that reads has the owner's sign-in, and the studio has no read-only one. An agent that ignores its prompt could change something early.
- A plan holds the version of each record it read. If the record changed since, the studio answers 409, and the step fails instead of overwriting.
- "Done already" is read from the studio, never remembered. A client is matched by email, a gallery by its address, a photo by its file name in the session.
- A session's photo list has no checksums. So two different photos with one file name in one session count as the same, and the step names what it skipped.
- Deleting needs more than an approval: the owner types the session's name. The studio also refuses if what uses the photos has changed since.
- A pause shows at most 30 photos, because a job publishes at most 32 files. Others are chosen by name.

![Plan, approve, apply](diagrams/sequence-studio-plan.png)

## Limits

Nothing capped what a run could use ([L2-282](../../../specs/L2.md#l2-282-limits-of-a-run)).

- `WorkflowBudgets.Of` adds up the outermost run and its nested runs from the ledger, so a restart changes nothing. Attempts are counted when they start. Cost is added when an attempt ends, and from the agent's reports while it runs.
- A hold is a `JobRequeued` event with `hold` and no computer. A new event type would stop older peers from reading the ledger. They ignore this one, so **a computer with an older Tutti can still start a held job**.
- A job created while a limit is reached is held in the same transaction. No computer sees it free.
- Limits aren't exact. Jobs that already run finish. Jobs that start at the same moment, before the hold arrives, also count and finish.
- Time passes without events, so runs with limits are checked at least every 10 seconds. Elapsed time includes pauses and holds.
- An old finished job is kept as a snapshot. It counts its attempts and its last reported cost.
- The limit's value is part of the email's key, so a raised limit is announced again.
- Emails and limits both use `workflow_runs.reported` to find the runs to look at.

![Hold a run at its limit](diagrams/sequence-limits.png)

## Does it hold for a night?

Each part has its own tests. This one puts them together ([L2-284](../../../specs/L2.md#l2-284-a-long-run-through-faults)), in `UnattendedSoakTests`.

**Result: the owner was needed 1 time instead of 7. That is 7 times fewer. The target of 10 was missed.**

| Same work, same faults | Before 293 (`36dce7e`) | Now |
| --- | --- | --- |
| Pieces of work finished | 102 | 102 |
| Times the owner was needed | 7 | 1 |
| Work per intervention | 14.6 | 102 |

The old code was run three times with the final script, the code of today four times. The order of the faults varied. The figures didn't.

Before, the owner cancelled the hung job, released held tasks three times, started a new run for what was left twice, and signed in once. Now they only sign in.

How to read this:

- Each fault happens once. More faults in a night would widen the gap, fewer would narrow it. The one sign-in is a floor: with a single unavoidable intervention, 10 times fewer needs at least ten before.
- The simulated owner looks every ten minutes, all night, and repairs several failures with one action. A real owner sleeps. This favours the old code.
- The old code didn't merge. Its owner had 36 changes to merge by hand. That isn't counted.
- Agents are fake and always do good work, except where the script says otherwise. This says nothing about the quality of real work.

To measure the old code again, copy the test there. It uses nothing newer:

```
git worktree add ../tutti-before 36dce7e
cp backend/tests/Tutti.Acceptance/UnattendedSoakTests.cs ../tutti-before/backend/tests/Tutti.Acceptance/
cd ../tutti-before/backend
TUTTI_SOAK_BASELINE=1 dotnet test tests/Tutti.Acceptance --filter UnattendedSoak --logger "console;verbosity=detailed"
```

It takes about six minutes. `TUTTI_SOAK_REPORT=<file>` writes the log while it runs.

The test found five faults that the separate tests had missed:

- A review checked out the newest commit of the branch. When another change was merged meanwhile, sound work was sent back. The review now checks out the commit of the work, and uses the branch only if that fails.
- Two computers could merge the same change, and a merge whose push was never reported failed, because its next try had nothing to commit. The mark in the commit message solves both.
- Two computers can do one job while the network is down. The ledger settles on one result later, perhaps not the one that was reviewed. The work was then done again, and in a narrow window an unreviewed change could be merged. A review now counts only for the change it was given.
- A sign-in on another computer, or before a restart, was missing from the score. It is now read from the ledger.
- Work that ended while the agent was signed out counted as a sign-in.

![A merge that was pushed but not reported](diagrams/sequence-merge-again.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-090](../../../specs/L2.md#l2-090-visual-workflows) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner builds a directed graph of jobs. A connector from A to B means B waits for A. Starting a run creates regular jobs under L2-020 and L2-032. Keep the workflow on the originating computer and replicate its jobs as usual. |
| [L2-275](../../../specs/L2.md#l2-275-resume-a-failed-run) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Failed steps get new jobs in the same run, and steps cancelled because of them run after. |
| [L2-276](../../../specs/L2.md#l2-276-what-happens-when-a-step-fails) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | A failed step can be skipped or repaired instead of ending its branch. |
| [L2-285](../../../specs/L2.md#l2-285-clients-start-saved-workflows) | [L1-020](../../../specs/L1.md#l1-020-client-programs-and-tokens) | A client starts the saved workflows that the owner chose for its token, and follows those runs. |
| [L2-287](../../../specs/L2.md#l2-287-files-from-earlier-steps) | [L1-026](../../../specs/L1.md#l1-026-workflows) | A step gets the files that chosen earlier steps published. |
| [L2-282](../../../specs/L2.md#l2-282-limits-of-a-run) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | A run can be limited in time, attempts and reported usage. |
| [L2-284](../../../specs/L2.md#l2-284-a-long-run-through-faults) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | One long run through ten faults needs the owner once. |
| [L2-291](../../../specs/L2.md#l2-291-shared-workflows-for-a-photography-studio) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Shared workflows run the 21 journeys of a photography studio, with the owner's approval before every change that matters. |

## Client view

| Field | Meaning |
| --- | --- |
| `id`, `workflowId`, `title`, `createdAt` | The run and the workflow it came from |
| `status`, `finished` | The run's status, and whether it is over. A failed branch shows as `Failed` while other steps still run |
| `steps` | Each step's number, title and status |
| `callback` | Its address and whether it was sent |

## Diagrams

The owner uses Tutti and the browser’s local model.

![Workflow context](diagrams/c4-context.png)

The originating computer stores the workflow. Peers receive job events.

![Containers](diagrams/c4-container.png)

The service separates graph checks from ledger writes.

![Workflow components](diagrams/c4-component.png)

A job reference connects a card to its execution.

![Workflow structure](diagrams/class.png)

The editor resolves automatic fields after checking the graph.

![Build a workflow](diagrams/sequence-edit.png)

One transaction makes a complete run visible.

![Start a workflow](diagrams/sequence-start.png)

The run view uses current job state on each visit.

![Follow a run](diagrams/sequence-follow.png)

## Workflow outcomes (L2-090 AC7)

The executing worker recognizes the workflow job key on any peer. Its preamble requires a first line of TUTTI_OK followed by nonblank evidence or TUTTI_FAILED followed by the blocker. Read only the fresh redacted file, strip the protocol line and bound summaries to 4,000 characters. Reject ambiguous text before branch publication. Generators retain schema validation for success and may instead return a JSON object with a failure string. The ledger propagates normal failure and cancellation. This checks an agent declaration. External side effects still need verification.

![Outcome handling](diagrams/sequence-outcome.png)
The list and detail projections share StatusOf. Failure takes precedence over pending task lists and parallel work.

### Bounded publication cards (L2-113 AC8)

During the [start sequence](diagrams/sequence-start.png), the origin reads the normalized GitHub checkpoint prefix. An exact second line of `@five-minute-limit` sets `TimeLimitSeconds` to 300 and `MaxAttempts` to 1 on that card before recording the batch. Text in the task cannot opt in. The existing worker applies the shorter of the profile and draft limits. Queueing, checkout and evidence verification occur outside the agent timer. Keep the marker in saved prompts and run them on an origin with issue 255 installed. Older origins ignore the line.

### Family Day research (395, L2-287)

Run 857541c8-583a-4505-9308-0e89d0c85dd3 published the files but step 10 saw only summaries. Use the file transfer sequence above on every dependency in this template. Each worker reads its predecessor's named JSON from the read-only input tree, treating records as data. Reconciliation inventories all eight sources before checking dates, duplicates and exclusions. A short text answer is never a substitute for a missing file. Historical runs retain their original definitions.

```mermaid
sequenceDiagram
  Discovery->>Specialists: local-sources.json via filesFrom
  Specialists->>Reconciliation: Eight complete JSON files
  Reconciliation->>Reconciliation: Validate and account for every row
  Reconciliation->>Owner: family-day.json or named blocker
```

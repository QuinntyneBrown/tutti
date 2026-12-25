# Pause a workflow for owner action

## Overview

A workflow connects steps in dependency order. A *pause* asks the owner to act before connected steps can proceed. For example, a staging release can wait for a configuration change between building and deploying. The originating computer keeps the run and can email the owner when a pause becomes ready. Independent branches can still run.

## Description

**Draft.** `WorkflowPage` adds a `kind: "pause"` card by button or drag. The card uses the existing prompt field for instructions and the optional `emailWhenPaused` flag for the owner's choice. The inspector hides agent settings. `WorkflowDefinition.Plan` validates each step in dependency order. A pause has no agent draft. Preview omits it from worker assignments. The existing parameter, template, file and schedule paths carry the same definition. Skipping a pause for one launch reconnects its predecessors.

**Dispatch.** `WorkflowService` reserves one ID for each real job. `WorkflowProgress` walks the plan in dependency order. It defers any job behind an unresolved pause or a deferred predecessor. A deferred job has a local ID and status but no ledger entry or job link. The node creates all other jobs with ordinary dependency rules. An edge through one or more pauses carries the nearest actual job IDs, once each, into the consumer's dependencies. That retains the agent's access to earlier results. The original plan and original job IDs supply edges from outside a repeated branch.

**Storage.** `WorkflowStore` keeps job reservations in `workflow_runs.jobs`. The job projection supplies current status once the node records a job. Separate job and pause projections support runs consisting only of pauses. Local `workflow_pauses` rows use the run and card IDs as their key. Each row records the pause and email states. Deleting a run cascades to its pauses. A ledger batch commits job events, generator registrations for newly released jobs, run changes and pause transitions together. Empty batches can commit local changes.

**Progress.** The scheduler checks unfinished pauses against ledger results, including peer results and changes observed during a restart. A pause moves from Blocked to Paused when all parents have succeeded or continued. A failed or cancelled parent cancels waiting descendants. The list includes every actionable pause beyond the latest 100 runs. Failed runs retain their failure and expose pending owner actions separately. Both loop and schedule checks use outstanding work to prevent overlap.

**Continuation.** The browser shows a numbered action above the graph for each active pause. The owner posts to `/api/workflows/{id}/pauses/{cardId}/continue`. The workflow lock serializes actions and scheduler ticks. An unknown pause returns 404. An unreached or cancelled pause returns 409. A repeated Continue succeeds without creating jobs. A new decision marks that pause Continued and releases eligible work in the same transaction. Membership is checked again before commit. The page refreshes the run after a decision.

**Email account.** `WorkflowEmailSettings` uses the owner-only `/api/workflows/email` endpoint. PUT validates an address, SMTP host, port, username and app password. The address is both sender and recipient. The node keeps the account in `ISecretStore` on this computer. GET omits the password. Replacing the account requires entering the password again. DELETE removes it. Workflow files cannot direct notifications to another address or server.

**Delivery.** `WorkflowNotifications` uses the pause rows as a durable queue. The node checks the queue on startup. A newly committed pause or retry wakes the dispatcher, so an idle node can wait without polling SQLite. `WorkflowEmailDispatcher` claims a Pending notification by changing it to Sending while the pause is active. The dispatcher reads the account and uses `IWorkflowMailer` outside the workflow lock. The SMTP adapter requires STARTTLS. A 20-second timeout covers credential lookup and delivery. The [branded message](../send-branded-email/README.md) includes HTML and plain text. It identifies the workflow and step and links to the run on the originating computer using its configured localhost port. It omits instructions, agent output and session credentials. The link only opens the page.

A successful send records Sent. Missing settings or a failed send leave the pause actionable. A restart turns interrupted sends into visible failures because the server might already have accepted the message. Only an explicit owner POST to `/api/workflows/{id}/pauses/{cardId}/retry-email` retries such a delivery. An email already in transit can arrive after Continue. The delivery result never changes the workflow decision.

### Decisions

A pause can ask for more than Continue ([L2-286](../../../specs/L2.md#l2-286-decisions-at-a-pause)). The card's optional `decision` holds `approval`, `backTo` (the job to send back to; none stops the branch), `rounds` and `questions`. `WorkflowDefinition.Plan` checks it. A pause without `decision` works as before.

**The form.** `GET /api/workflows/{id}/pauses/{cardId}` gives the round, the files that earlier steps published and the saved draft. `PUT …/draft` keeps what the owner has typed in `workflow_pauses.draft`; the page sends it a moment after each change. `POST …/decide` takes the round, whether it is approved, the answers and the reason. `PauseDecisions` checks each answer against its question. Files must come from a step before the pause. A file answer stores the job, file ID and name. Pictures are shown from `GET /api/workflows/{id}/artifacts/{jobId}/{fileId}/preview`, which reads the type from the first bytes and refuses anything but PNG, JPEG, GIF and WebP.

**Deciding once.** Each decision is added to `workflow_pauses.decisions`, and its place in that list is its round. The workflow lock orders requests. A request for a round that is already decided succeeds if it says the same, and is `409` otherwise. The decision, the new state of the run and the new jobs are saved in one transaction.

**Answers.** `WorkflowProgress` walks the plan in dependency order and collects the answers of every pause before each step. It puts them before the job's prompt as one line of JSON, after the marker lines that Tutti reads. JSON keeps line breaks inside strings, so an answer cannot add a marker or a line of its own. Parameters are expanded when a run starts, so braces in an answer stay as they are. A nested run keeps what its parent handed it in `workflow_runs.inherited`, because it may reach its first job much later.

**Sending back.** The path is the chosen job and every step that comes after it and before the pause. Each job and nested run on it gets a new ID, each pause on it asks again, and task lists of replaced jobs are dropped, as when a run is resumed. The new job of the chosen step gets the reason and depends on the job it replaces, so the agent has the earlier result. `resumes` records which job replaced which, with `sentBack: true`. The pause sends its email again if it has one.

**Declining for good.** The pause becomes Cancelled, which cancels what waits for it. `WorkflowRecovery` treats a declined pause as a cause that nobody can choose, so a resume leaves its branch alone.

![A decision that sends work back](diagrams/sequence-decide.png)

### Other emails

A paused run can also be reported when it makes no progress, if the pause itself has no email ([Emails about a run](../send-branded-email/README.md#emails-about-a-run)).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-257](../../../specs/L2.md#l2-257-workflow-pauses) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner can place a Pause anywhere in a workflow, receive an optional email when action is needed and continue that run. |
| [L2-286](../../../specs/L2.md#l2-286-decisions-at-a-pause) | [L1-026](../../../specs/L1.md#l1-026-workflows) | A pause can ask for approval and answers, pass the answers on, and send work back. |

## Diagrams

The owner returns to Tutti to release work.

![Owner and mail provider](diagrams/c4-context.png)

Only the originating computer holds account details and pending decisions.

![Browser, node and stores](diagrams/c4-container.png)

Scheduling and notification delivery run independently.

![Node responsibilities](diagrams/c4-component.png)

Each run owns separate pause states and job reservations.

![Workflow types](diagrams/class.png)

Validation and reservation precede dispatch. The scheduler can reach a pause while the browser is closed.

![Starting a workflow with a pause](diagrams/sequence-start.png)

The settings form submits an account separately from a workflow definition.

![Saving the owner account](diagrams/sequence-settings.png)

The dispatcher records a delivery attempt before contacting the provider. Recovery needs an explicit retry.

![Notification and retry](diagrams/sequence-email.png)

A committed decision survives a lost response. A second decision observes the same run.

![Continuing the run](diagrams/sequence-continue.png)

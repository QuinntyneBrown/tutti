# Create jobs from a task list

## Overview

A task generator is a job whose answer is a file of structured tasks. The owner enables it on a job or loop and chooses automatic queuing or review. A batch is the single list produced by one job in one run. Each accepted task becomes a regular job with a link to its parent. The originating computer handles the batch even when a peer does the work.

## Description

**Editor.** The Create jobs from tasks checkbox sets WorkflowCard.Generation to `auto` or `review`. Clearing it returns the card to ordinary execution. Templates and new drafts carry only this choice. The inspector shows the 20-task limit. The run list includes outstanding reviews ahead of the latest 100 runs and shows each run once. The run header moves keyboard focus to the first outstanding review. WorkflowTaskList displays each title and full prompt for review, then job links and live status after dispatch.

**Output contract.** WorkflowDefinition.Plan gives a marked card a JobOutputSpec with the WorkflowTasks schema. The existing JobWorker preamble tells the agent to write its answer to `TUTTI_OUTPUT_FILE`. The job prompt stays intact. The output is a JSON object with one tasks array of zero to 20 entries. Each entry has a title up to 200 characters and a self-contained prompt up to 8,192 characters. The worker checks the file size, masks secrets and validates the schema under L2-065 and L2-066. The originating node checks the same schema and validates every draft before queuing. Extra fields are refused. Generated jobs inherit the original repository, ref, model tier (L2-313 AC2) and publishing choice. The task output cannot request new authority.

**Issue dependencies.** A generator with `@issue-graph` on its first prompt line uses a separate schema. Each of up to 256 tasks adds a positive issue ID and an `after` array. The template can place common implementation instructions after an `@each-issue` line. The origin appends them to each prompt before review. It limits each expanded prompt to 8,192 characters, the aggregate title and prompt bytes to 256 KiB and each task to 31 distinct prerequisites. The first edge belongs to the generator.

The planner reads local Markdown as data. Selected epics expand to open work plus prerequisite closure. The origin validates every field and computes a topological order before inserting anything. Missing references, duplicate identifiers and cycles invalidate the batch. The stored review retains the local identifiers and dependencies. Approval allocates a fresh job ID per issue and translates only the current batch's identifiers into ledger edges. The scheduler releases each ready branch independently and uses existing failure propagation. A repeat receives new identifiers.

**Mixed issue types.** The planner treats Slice, Bug and Operations as work and Epic as a container. It reads every numbered file before it applies the selection, so an unreadable heading, status, type or dependency line is kept with its row instead of ending the run. The planner raises it when it visits that open issue as a selected item or a prerequisite. Finished issues and issues outside the plan never block it. Duplicate numbers still stop the plan because no edge to them is certain.

**Processing.** WorkflowService registers one waiting batch per generator in the same SQLite transaction as its parent job. WorkflowScheduler invokes WorkflowService.Tick. WorkflowTasks finds terminal parents through the local job projection. Failed and cancelled jobs never produce children. A successful, valid batch with no tasks finishes empty. A batch needing review is stored locally with no child IDs. Automatic lists go straight to dispatch. Each iteration of a loop creates its own batch. Open reviews and unfinished children keep the prior run active. Existing graph links still depend on the explicitly connected jobs.

**Review.** Owner POSTs to `/api/workflows/{runId}/tasks/{cardId}/approve` and `/dismiss` identify the stored list. The server uses the stored values for every decision. Approving sends the whole batch through the dispatch path. Dismissal is final for that batch. Same-action retries are harmless. A competing decision gets a conflict. The page retains the tasks if a request fails. Opening a review dismisses the last workflow confirmation. Transient refresh failures show an alert and retry after three seconds.

**Durability.** WorkflowService serializes decisions and ticks. Each child has a fresh ID and deduplication key, depends on the parent and has no generator registration. Ordinary children have no output schema. LocalLedger.RecordBatch writes each child event and updates the batch conditionally from its prior state in one transaction. A failed write leaves the original state for a retry. Only the originating node has the registration. On restart it resumes waiting and review batches. WorkflowStore combines batch states and projected child jobs with the original graph to compute run status and counts. Leaving the factory removes all registrations.

## Independent issue review

![Long-running workflow checkpoints](diagrams/sequence-quality.png)

A generator can put `@quality-gate` on the line following `@issue-graph`. The planner gives only issue numbers and edges. The owner supplies review instructions under `@review-issue`, integration instructions under `@verify-integration` and assignment instructions under `@each-issue`. A repository is required and branch publication is disabled.

The origin persists the proposed issues, direct predecessors, job IDs, phases, rounds, outcomes and feedback in the existing task batch. It dispatches only work whose predecessors have accepted reviews. This prevents a failed attempt from cancelling its entire dependency chain. The existing worker schema requires a Git commit, summary, checks and the exact change text. The origin verifies its size and digest against a published artifact. An independent reviewer receives the change as data and must give a decision, reasons, checks and the same base commit. The worker cannot choose a different repository, ref, agent profile or dependency.

After a rejection the next implementation receives the prior change and actionable feedback. A technical failure of a review retries that review. Two automatic redos per round bound cost. A cancellation or an exhausted round needs an owner decision. The workflow keeps unrelated work moving before it asks. A final review waits for the owner to integrate accepted artifacts. A failing integration check returns to review so the owner can fix the source before checking again.

All transitions and any newly created jobs share the ledger transaction. Only the origin evaluates terminal jobs. The active list excludes unissued rows. The owner sees only the proposed next actions at review, while the attempt history retains links to past artifacts. The batch decides run status so a corrected failure cannot mask a later success. The default job timeout and the worker’s claim recovery policy still apply to each attempt.

## GitHub publication checkpoints

The [Software Development template](../../../workflows/software-development.workflow.json) applies the same publication policy to the original jobs and the implementation jobs they produce. The worker uses the authenticated GitHub account and the verified repository branch. Tutti grants no additional filesystem or network access.

**Checkout (L2-113 AC12).** The bundled policy uses a repository subdirectory of the job workspace when the worker supplies no writable projects directory. Each worker checks the remote revision before continuing. Generated tasks inherit this policy through the existing prefix. Bundle refresh updates the template for new runs. Saved runs keep their original destinations. No worker permission changes are needed.

**Agent instructions (L2-113 AC13).** Card 13 runs after card 1. Cards 2, 4, 6 and 8 depend on it, so every later agent starts with the shared instructions. Card IDs are stable identities, not positions, so existing IDs stay the same. AGENTS.md is the only maintained file. The other agent files contain `@AGENTS.md`. The card keeps unique existing instructions by moving them into AGENTS.md first.

**Mandatory skills and test rules (L2-113 AC14–AC16).** Each assignment names its mandatory skill. The project template supplies the skills in `.claude/skills` and `.agents/skills`, so every new repository has its own copy. The test rules sit in the shared policy before `@task`, so every generated worker inherits them. The estimate rule appears in the journeys, planning and generator assignments.

**Design rounds (L2-113 AC19–AC21).** Card 15 researches similar apps and writes the rubric. Card 3 creates and scores the initial design. Card 16 is a nested workflow of ten connected rounds and a final lock step. Each round is a separate job, so a fresh agent judges the previous result and a failed round can resume. A timed loop cannot run inside a nested workflow and has no fixed count. Each round commits its record and scoreboard entry. Card 5 depends on card 16, so mocks use only the locked design.

**Visual parity (L2-113 AC17–AC18).** Card 11 is a nested workflow with the generator as its only step. The scheduler holds card 14 until that child run, including its generated jobs, has succeeded. Connecting card 14 directly to a generator would start it as soon as the list was ready. Card 14 embeds the visual parity workflow. Its values point to the new repository, the whole application and docs/designs.md. It has no placement or tier of its own and inherits those of the run.

**Policy.** The first line `@github-checkpoints` opts a card into the contract. The block ends at a line containing `@task`. The text before that delimiter gives the owner's checkout, testing, publication and verification rules. The text after it describes one job. Both parts contain instructions. WorkflowDefinition validates the block during planning. Existing workflow files and ordinary text jobs retain their formats.

**Skill use.** Each Software Development card puts discovery, verification and reporting before `@task` so generated workers inherit them even when the planner omits them. Each assignment names its own skills or capabilities. Implementation workers also inherit the issue and incremental delivery skills. Limit generated assignments to 4,500 characters to leave space for the policy. Workers record applied skills and concrete results in existing checkpoint summaries. Tutti validates the record structure. Reviewers assess the evidence against the artifacts.

**Mock coverage.** Job 5 uses the Magic Patterns links from job 3. It checks the manifest, gallery, keyboard access and rendered states before job 12 extracts the design system. Requirements can finish independently, so job 10 reconciles the mock inventory with the completed requirements before queuing implementation.

**Acceptance tests.** Jobs 7 and 10 map criteria to tests and identify reusable page and component objects. Job 11 passes the cases to each worker. The inherited policy requires red, green and regression evidence. Browser specs assert visible outcomes while Playwright page objects own locators and interactions. Static mock inspection cannot demonstrate a working journey.

**Progress.** An agent checks for publishable changes at least every 15 minutes of active implementation. A completed change goes to GitHub before the next independent change and before handoff. A failed check, access problem or conflict defers publication. The agent records the reason, preserves the work and retries after correction. Each push includes only intended commits after the repository checks run. The agent compares the remote tip with the commit or fetches the branch and checks ancestry after a concurrent push.

**Evidence.** A marked job returns a nonempty `checkpoints` array with a summary per record. A marked generator returns `tasks` and `checkpoints`. Each record identifies the GitHub repository, branch, full commit ID, action, checks and verification method. Each git:publish job requires a new verified commit. A retry may recover its own earlier marked merge. The agent reports a blocker through the existing workflow failure object. JobWorker validates the answer against the job's JSON schema before recording success. Tutti checks the reported evidence. The agent performs the remote read. The contract adds no background Git writer or GitHub credentials. It does not measure elapsed work inside an agent.

**Generated work.** WorkflowTasks rechecks the parent answer at the origin and prefixes the saved policy to each child before validating the whole list. The 8,192-character limit applies after expansion. A malformed record or an oversized task rejects the batch before any job enters the queue. The stored review and the queued draft contain the same instructions. The parent determines the child's output schema and access. A task cannot opt itself into a different contract.

**Moving branches.** Parallel Epics keeps publication with the integrator. A valid review of a different revision cannot certify a submission. IssueReview sends the prior change to the implementer for a new check on the original repository ref. The ordinary correction limit applies and the dependency remains blocked. A failed review process retries the review. The final check still reads the integrated ref. No peer supplied value changes the repository or ref.

![Publish a change and queue its follow-up jobs](diagrams/sequence-publication.png)

![Refresh a submission after a push](diagrams/sequence-revision.png)

## Merge accepted changes

The owner used to download every accepted patch and apply it by hand before later issues could rely on it ([L2-278](../../../specs/L2.md#l2-278-merge-accepted-changes)).

- A merge is a third step, `integrate`, between `review` and the issues that wait. With merging on, an issue counts as finished when it is integrated instead of accepted.
- The merge is an ordinary `implement` job with the checkpoint evidence of [L2-113](../../../specs/L2.md#l2-113-github-publication-checkpoints). Workers already verify such jobs against the remote, so older workers can run them too.
- An agent runs the merge, because only the project's own documents say how to build and test it. Tutti can prove that a commit reached the branch. It can't prove that the checks were run; the final verification does that again.
- `WorkflowTaskStore.Integrating` lists merges in progress on this computer. Another merge for the same repository and branch waits. Computers that merge into one branch from separate runs meet in Git, where a push that isn't up to date is refused.
- A failed job now records the commit when its work reached the branch all the same. `IssueReview` then takes the merge as done.
- The change is still limited to 24 KiB of text.

![Merge an accepted change](diagrams/sequence-merge.png)

## Release reviews automatically

One stop late in the evening used to cost the whole night ([L2-277](../../../specs/L2.md#l2-277-release-reviews-automatically)).

- `check.because` says why a task is held: `final`, `rounds`, `repeated`, `cancelled` or `rejected`. Tasks held before this version have none and wait for the owner.
- A round is worked out from the attempt number, so nothing has to be counted or restored.
- The comparison of two reasons is by words, without an agent. A reviewer who words the same objection quite differently gets past it, and the allowed rounds then end the item.
- A list with held tasks keeps the stage `Auditing` while others run. `held` lists them apart, and approving works in that stage too.
- A final verification that rejects the result is held even with rounds left. Running it again on the same commit would change nothing.

![A review objects during an unattended run](diagrams/sequence-release.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-093](../../../specs/L2.md#l2-093-jobs-from-workflow-tasks) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to mark a job as a task generator, turn its structured task list into follow-up jobs and follow the results in the same workflow. |
| [L2-113](../../../specs/L2.md#l2-113-github-publication-checkpoints) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The Software Development workflow shall instruct each agent to push ready changes to GitHub regularly and require a record of the remote revision and checks before accepting a job. |
| [L2-278](../../../specs/L2.md#l2-278-merge-accepted-changes) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | An accepted change is merged by a job of its own before dependent issues start. |
| [L2-277](../../../specs/L2.md#l2-277-release-reviews-automatically) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Stops that the owner allowed beforehand are released and recorded. |

## Diagrams

The worker can run on another computer.

![Context](diagrams/c4-context.png)

Only the originating computer owns the batch.

![Containers](diagrams/c4-container.png)

The workflow service coordinates ticks and decisions.

![Components](diagrams/c4-component.png)

A batch joins one generator to at most 20 tasks.

![Structure](diagrams/class.png)

Registration is part of the parent job transaction.

![Register](diagrams/sequence-register.png)

The originating node accepts a complete task list or none of it.

![Process](diagrams/sequence-process.png)

Review uses only the batch stored on the node.

![Decide](diagrams/sequence-decide.png)

The owner can inspect each job after the workflow has finished.

![Follow](diagrams/sequence-follow.png)

### Large assignments and reviews

For a quality-gated job requiring Codex, the origin sizes the complete instructions using the worker preamble, including every applicable dependency summary, output schema and submitted change. It reserves space for a machine-specific workspace path. Above the [argument budget](../../agents/agent-profiles/README.md#large-codex-jobs), the job additionally requires `input:codex-stdin` before entering the ledger. Existing capability matching keeps older peers from claiming such jobs. Small jobs remain available to older peers. If no compatible worker is online, the job waits with the missing capability visible. It consumes no correction attempts. The worker sizes the actual input again in its own workspace.

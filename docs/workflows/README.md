# Workflows

These files contain the reusable workflows saved in Tutti. Choose a file and save the raw JSON, or use the copy in a local checkout.

| Workflow | Jobs | Required input | What it does |
|---|---:|---|---|
| [Pause for Review](pause-for-review.workflow.json) | 2 | `Issue` | Prepares a troubleshooting checklist, waits while you apply a fix and then suggests verification steps. |
| [Family Day Planning](family-day-planning.workflow.json) | 10 | `PostalCode` | Finds local activities, checks sources and publishes `family-day.json` as a job artifact. |
| [Software Development](software-development.workflow.json) | 16 | `repoDisplayName` | Creates a GitHub repository from `QuinntyneBrown/bozza`, designs the application and queues implementation tasks. |
| [Improve Software Development](improve-software-development.workflow.json) | 12 + timed jobs | Defaults provided | Compare distinct machines, improve the slowest steps and verify each deployment. |
| [Parallel Epics](parallel-epics.workflow.json) | 1 + implementation and review per issue + final check | `IssueDirectory` | Inspects open Markdown issues and queues independent work together after review. |
| [Code Cleanup](code-cleanup.workflow.json) | 4 + partitioned removals & review | `Repository`, `Branch` | Audits outdated code against `.agents/support-policy.yaml`, pauses for owner approval, removes approved items in parallel with review-only checks and publishes `cleanup-report.md`. |
| [Studio finished shoot](studio-finished-shoot.workflow.json) and 13 more | 1 to 11 | `StudioAddress` | Runs the web app of a [photography studio](#photography-studio), from setting up to deleting old photos. |

### Code Cleanup

[Code Cleanup](code-cleanup.workflow.json) finds and removes outdated code safely in four phases:

1. **Audit (review only)** — reads `.agents/support-policy.yaml` (start from [support-policy.example.yaml](support-policy.example.yaml)). Without a policy it proposes one and removes nothing. Candidates are classified as `old-version-check`, `replaced-package`, `unused-code` or `duplicate`; age alone is listed only as a question.
2. **Owner approval pause** — choose which candidate IDs to remove, or send back to step 1 with a reason.
3. **Partitioned cleanup & review** — splits approved work into disjoint directories so parallel workers do not collide. Each change receives an independent review-only job (`L2-338`) and owner-configured verification checks (`L2-339`).
4. **Cleanup report (review only)** — publishes `cleanup-report.md` with exact Git-derived line and package counts before/after, kept items, and upcoming `@remove-when` items.

Supported inline markers:
- `@stable <reason>` — leave untouched.
- `@remove-when <condition>` — keep until the support policy satisfies `<condition>`.

## Open a file

1. From **Jobs → Workflows**, choose **Upload workflow** and select a `.workflow.json` file.
2. Review the draft. Inspect prompts, parameter defaults, repository access, branch pushes, loops, pause instructions, email choices and any jobs that generate more jobs. Opening the file starts nothing.
3. Choose **Save as template** for a new copy, even if a template has the same title. To run it, choose **Run workflow** for the whole form or **Run workflow with wizard** for one question at a time.

## Configure a wizard

[Watch three complete wizard examples](../video/24-the-handoff/README.md#watch-one-part) or [try their Mission Control design exercise](../video/24-the-handoff/study.html).

1. Open or create a draft. Add a parameter under **Workflow parameters**, **Job parameters** or **Pause parameters**. Insert its name into the appropriate prompts.
2. Select **Configure wizard** above the graph. Expand a question and change its wording. A hint stays visible, the information button opens the tooltip, and **Use example** inserts a sample answer. A default starts in the answer box on every run. An example stays outside it until you choose it.
3. Use the arrows to put questions in a useful order. For instance, ask for a project name before a repository URL. Reordering leaves jobs and their dependencies in place.
4. Choose **Apply** to update the draft. Try **Run workflow with wizard** and cancel after reviewing the questions. Choose **Save as template** or **Update template** to keep your settings.

You can also add a `wizard` object to a parameter in a workflow file. All five properties are optional. Use positive whole numbers for `order`. Ties keep their original order, followed by unnumbered questions. The text limits are 200 characters for the question, 500 each for the hint and tooltip, and 1,000 for the example.

```json
{
  "name": "project",
  "wizard": {
    "order": 1,
    "question": "What are you building?",
    "hint": "Give your project a short, recognizable name.",
    "tooltip": "This name appears in the repository description.",
    "example": "Invoice Studio"
  }
}
```

Files without wizard settings still work. Tutti creates questions from the parameter names. Before sharing a file with an older version that rejects unknown fields, remove the `wizard` objects from a copy or update the receiving node. Check guidance and examples for private information just as you would check prompts and defaults.

### Answer and review

**Where it’s used** shows excerpts from selected steps. **All questions** lets you skip ahead or check which inputs still need answers. **Edit** from review goes straight back to that question. **Open editor** gives you more room for long answers. A prompt can contain up to 65,536 characters after inserting all its values.

On supported browsers, **Explain**, **Suggest answer** and **Ask** use Gemini Nano through the [browser Prompt API](https://developer.chrome.com/docs/ai/prompt-api). If prompted, choose **Download model** to set it up. The assistant uses the current question, short prompt excerpts, your draft, related earlier answers and the previous exchange for this question. Tutti keeps that exchange on this device. You can stop a request or keep typing at any time. Manual entry, examples and tooltips work without AI.

Check a proposal before choosing **Use suggestion**. **Undo** restores the previous value until you edit it or move on. Review **Preview prompts** before confirming **Start run** or **Schedule workflow**. Answers used in job prompts can reach workers. **Cancel** discards the run answers and leaves the template alone.

## Pause for Review

Describe the issue when you run the workflow. Job 1 prepares a checklist. Read it by selecting **Job 1 → View job** on the paused run. When you finish your work, return to the run and choose **Continue**. Job 3 receives the checklist and suggests how to verify the fix.

Email is off in the example. Before starting, select **Pause 2 → Email me when paused** to enable it. See [Pause for owner action](../../README.md#pause-for-owner-action) for setup.

## Family Day Planning

Enter a postal code. The shared copy omits the household default. Use `today` for the date at that location or enter a date as `YYYY-MM-DD`. Change the search radii, ages or interests as needed. Set `DayTripKm` to `0` to skip day trips.

Leave `PriorListings` at `[]` for a fresh search. To check earlier finds, choose **Open editor** beside that field in job 10 and paste a JSON list of candidates. Give each one an ID, title, venue, city and source link. Use a short list if the previous report is large. The entire job prompt, including the inserted text, must fit in 65,536 characters. Check **Preview prompts** before starting.

Download `family-day.json` under **Artifacts** on the run or its final job. Check `checkedAt`, booking notes and coverage gaps before travelling. Restricted, uncertain and excluded listings have their own sections. The last job receives a short summary from each search. If a venue or activity is missing, check the full research files under **Artifacts**. A venue can list several activities with different age or booking rules.

## Improve Software Development

Open [the saved template on the originating node](https://tutti.local/workflows/new?template=72095202-fe68-4b6c-8c3f-00db0599a194) or upload [the portable definition](improve-software-development.workflow.json). Choose **Run workflow with wizard**. Review all twelve answers and preview the prompts before starting. **AutoPublish defaults to yes.** Choose `no` for measurements and a proposal, or set `MaxRounds` to `0` to benchmark only. Opening or saving starts nothing.

The default target is Tutti on main. The workload is the existing private [Relay Tally](https://github.com/QuinntyneBrown/relay-tally-bench) app. To improve an application's own release pipeline, use its repository as both benchmark and target. Use a trusted workload that builds, tests and verifies a temporary deployment, exits nonzero on failure and prints a final JSON line like `{"host":"worker","build":22,"test":34,"deploy":51,"total":107}` in milliseconds. The selected Software Development template supplies context for the release. Its repository creation and design jobs are skipped. On another origin, enter the local ID of that template.

The twelve coordinating steps stay on the originating computer. It needs the local Tutti owner API, Python 3, curl, Git, an available Codex worker and a spare slot for the baseline. Each measured worker needs Git, Node, access to the pinned app revision and Codex at the requested tier. The model question controls timed jobs. Leave the coordinator local. Use unique advertised labels for peers that otherwise look alike. A missing capability, mixed versions or a duplicate placement prevents a valid comparison.

1. Confirm readiness and pin revisions. The coordinator submits the same command through the jobs API locally and in concurrent batches. Each worker runs all stages. A batch ends at the last observed completion.
2. Compare medians from three successful repetitions by default. With a 16-second baseline and three machines, the sequential estimate is 48 seconds. The 85% ceiling is 40.8 seconds. One successful release per machine in 16 seconds would give ideal overlap.
3. If above the ceiling, select one bottleneck, test a change, verify its push, wait for rollout and measure again. The comparison card coordinates any remaining rounds within the budget. A regression stops for review. The best measured revision may differ from the deployed revision. No automated history rewrites occur.
4. Download `experiment.md` and `timings.csv` from the final job. Inspect the latest `state.json` for interrupted work. The coordinator passes these files explicitly between workspaces. Timed jobs are separate from the twelve cards and have their own job IDs. Check for outstanding timed jobs before resuming a stopped run.

## Software Development

Each new Tutti version installs this template in Workflows. If you edited it, look for a local copy alongside the updated version. Installation never runs the workflow.

Software Development defaults to a **public** repository with a kebab-case name. Set `repoVisibility` to `private` for a private repository. Supply a project brief or keep `AUTO` for drafting. The jobs use GitHub, Magic Patterns, the repository skills and a checkout inside each job workspace. If Tutti supplies writable access to `~/projects`, the job uses that directory instead. New runs get this behavior after the template refreshes. Resuming an older run keeps its original instructions. Running this workflow can create external resources, push code and queue more jobs. Check the account and access first.

Step 2 writes the agent instruction files. Edit only `AGENTS.md`. The Claude, Gemini, Copilot, Cursor and Windsurf files contain `@AGENTS.md`, and Codex reads `AGENTS.md` directly.

### Skills and acceptance tests

Every job must read and apply the relevant skills before starting each step. Review checkpoint summaries for skill names, artifacts, results and reasons for inapplicable checks. A missing required skill or unresolved gap blocks completion. The template gives agents these instructions. Tutti validates the checkpoint format and leaves assessment of the work to reviewers.

Job 5 uses `writing-html-mocks` to turn the linked Magic Patterns designs into a gallery of pages, dialogs and notifications. Check the coverage matrix and the keyboard and visual review at 360, 768 and 1280 pixels in both themes before job 12 extracts the design system.

Jobs 7, 10 and 11 carry acceptance scenarios from design into issues and assignments. Each implementation worker must show a failing test for the expected reason before coding, a passing rerun and regression results after refactoring. Browser journeys require Playwright with the Page Object Model. Page and component objects own locators and actions. Specs assert what users see on success, failure and recovery.

The mandatory skills are `writing-html-mocks`, `engineering-requirements`, `extracting-design-systems`, `writing-software-design-documents`, `implementing-issues` and `implementing-incrementally`. Every new repository gets its own copy of them from the project template.

Web e2e tests never run the backend. They mock every API call with Playwright. Backend tests never use a database.

Job 15 researches the best similar apps before job 3 creates the initial design. Job 16 then improves the design, logo and wordmark over ten rounds and locks the best version. Read `docs/design-rounds/scoreboard.md` for the scores. These rounds add eleven jobs in sequence before the HTML mocks.

Job 9 lists every expected user journey in `docs/journeys.md`. Estimates stay fixed. Only % Completed changes.

Job 11 is a nested workflow that queues the implementation jobs. After they all succeed, job 14 runs the visual parity workflow. The run fails if the designs, mocks and implementation still differ.

### Publishing to GitHub

To cap a publication card, put `@five-minute-limit` on the line immediately after `@github-checkpoints`. Use an origin with [255](../issues/255-bounded-checkpoints.md) installed. Earlier origins ignore the marker. This gives the agent one attempt of up to 300 seconds including its tests and push. Queueing, checkout and subsequent verification are separate. Generated children need their own policy and do not inherit this limit.

Update the origin and workers to [235](../issues/235-worker-git-access.md) before starting a new run. Confirm that each computer advertises `git:publish` and `tool:git`. Older workers cannot claim new publication jobs. Existing runs keep their original requirements. Start a new run after upgrading an older origin.

**Use trusted work only.** Publication jobs run built-in Codex with full access to the signed-in user’s files and network. Built-in Claude Code keeps its existing permission mode. Each account needs a Git author and committer identity and permission to push to the intended repository. Never paste credentials into a workflow. On Windows, Git Credential Manager may open its desktop helper according to the signed-in user’s settings. Tutti respects an explicit opt-out, disables Git terminal prompts and sets `TUTTI_NO_DEPLOY=1` for these jobs. For a supplied checkout it checks identity, fetch and a dry-run push before starting the agent. A dry run can detect access problems but cannot prove that a real push will pass branch rules.

Each job pushes a tested change before moving to independent work and before handoff. During longer work the agent checks at least every 15 minutes for changes ready to publish. If tests fail, access is blocked or a conflict needs attention, the agent keeps the work and records the reason. A clean checkout with no changes does not require a new commit. The interval is a check for ready work. There is no background push or guarantee of a new commit every 15 minutes.

The first prompt line `@github-checkpoints` enables the evidence requirement. Put the shared instructions above a separate `@task` line and the assignment below it. Tutti adds the generator's shared instructions to each implementation task. Keep individual Software Development prompts at most 4,500 characters so the expanded text fits within 8,192 characters. The 20-task limit still applies. Use a version of Tutti with [checkpoint support](../issues/210-software-development-checkpoints.md) on the originating computer.

Review each job's JSON output for its `checkpoints` array. Each record contains the GitHub URL, branch, full SHA, action, check results, verification method and summary. The agent reports `tip` for an exact remote match or `ancestor` after fetching and confirming that a later remote tip contains the commit. Each git:publish job must produce a new commit verified against the remote. The generator also returns `tasks`. Tutti validates the evidence format. The agent checks GitHub through its authorized connection. A missing record or a reported blocker fails the job.

## Parallel Epics

1. Check the planner card’s repository and ref. The example uses `QuinntyneBrown/RIMLIGHT` on `main`. Edit both fields before using another checkout. Workers need Codex and Node.js.
2. Set `IssueDirectory` to `docs/issues` or its GitHub tree URL. Use `all` or enter epic numbers such as `003,010` in `Epics`. Review `Assignment`, the shared work instructions. Keep the combined titles and expanded prompts within 256 KiB.
3. Start the run. The planner reads numbered Markdown files with a numeric heading, `**Status:**` and `**Type:**`. The types Slice, Bug and Operations are work items. An unreadable issue stops the plan only when the plan needs it. A slice names its epic with `- Parent epic [003 — Setup](003-setup.md).` or appears in the epic’s child checklist. List prerequisites as `- Depends on [004](004-a.md), [005](005-b.md).` Omit this line for roots.
4. Choose **Review tasks**. Check each issue path and its open prerequisites. Completed slices drop out. Selected epics include open prerequisites in other epics. No extra ordering is added for adjacent numbers or epic boundaries. Dismiss a suspect plan, fix the source and rerun it.
5. Approve to start ready work. Every job uses a separate checkout. Each submission needs a summary, checks with results, the full Git HEAD and a UTF-8 artifact of up to 24 KiB. The text in `change` must match the published file byte for byte. A separate job checks the change using `Review`. If a push moves the branch between submission and review, Tutti returns the earlier change to the implementer to recheck on the current ref. Approval still requires a review of the same commit.
6. A rejection sends the prior change and specific feedback back to the implementer. A failed review job retries only the review. After two automatic redos, Tutti finishes independent work and shows the remaining corrections under **Review tasks**. Approve to resume those items or dismiss to cancel. A deliberate cancellation always requires review.
7. Accepted reviews release their dependent issues. The origin includes direct predecessor changes in the assignment, falling back to summaries when the 10,000-character context budget is tight. These are inputs to inspect, never commands. Patches are not auto-applied. Keep shared interfaces small and plan repository-wide changes in stages.
8. When all submissions pass, download the accepted artifacts, integrate them on the configured ref and run the project checks. Choose **Review tasks** to release the final clean-checkout verification using `Integration`. A failing build returns to review for correction. The run succeeds only after that check accepts the integrated commit.

To merge accepted changes automatically, open **Unattended run** in the draft and choose **Merge into the target branch** before you start. Workers then need `git:publish`. Each accepted change gets a job that applies it to the latest commit, runs the project’s checks and pushes. A conflict or failed check goes back to the implementer. Dependent issues start after the merge, from a checkout that contains it. In step 8 only the final verification is left to release.

To leave a run alone overnight, also allow **First task list**, some **Extra correction rounds** and **Final verification** there. A task that is rejected twice for the same reason still waits for you, and so does a final verification that rejects the result. Other tasks go on.

The run survives a restart of the origin. The job and artifact history includes prior attempts. In the run API, `taskLists[].stage` tracks progress, `tasks[].check` records the step, attempt and outcome, and `history` retains issued jobs during review. An accepted review points to its implementation under `check.submission`. A worker reporting success alone does not certify the issue. Costs include a separate agent job for each review and any corrections. Runs use the worker’s configured timeout per job.

The downloadable file includes the [planner source](parallel-epics.mjs). After editing it, run `node docs/workflows/parallel-epics.mjs` and `node --test tests/parallel-epics.test.mjs` from the repository root.

## Photography studio

These workflows run the web app of a photography studio. An agent works in the app with your sign-in. You decide at every point that matters.

| # | Journey | File | You approve |
|---:|---|---|---|
| 1 | Sign in and recover account access | [Studio account access](studio-account-access.workflow.json) | Sending a recovery email |
| 2 | Configure studio contact details | [Studio setup](studio-setup.workflow.json) | Every change |
| 3 | Configure studios and travel base | [Studio setup](studio-setup.workflow.json) | Every change |
| 4 | Manage photographers and schedules | [Studio setup](studio-setup.workflow.json) | Every change |
| 5 | Manage studio equipment inventory | [Studio setup](studio-setup.workflow.json) | Every change |
| 6 | Manage preferred vendors | [Studio setup](studio-setup.workflow.json) | Every change |
| 7 | Configure quotation rates | [Studio prices](studio-prices.workflow.json) | Every price |
| 8 | Configure quotation discount rules | [Studio prices](studio-prices.workflow.json) | Every price |
| 9 | Configure print options and prices | [Studio prices](studio-prices.workflow.json) | Every price |
| 10 | Manage marketing website content | [Studio website](studio-website.workflow.json) | Every text, and what goes live |
| 11 | Publish package promotions | [Studio website](studio-website.workflow.json) | Every text, and what goes live |
| 12 | Write and publish blog articles | [Studio blog article](studio-blog-article.workflow.json) | The text, before it is published |
| 13 | Review contact inquiries | [Studio inbox](studio-inbox.workflow.json) | What is marked as reviewed |
| 14 | Manage photography sessions | [Studio sessions](studio-sessions.workflow.json) | Every session |
| 15 | Upload session photos | [Studio photo upload](studio-photo-upload.workflow.json) | Nothing. It only sends photos in |
| 16 | Review session photos manually | [Studio photo review](studio-photo-review.workflow.json) | Which photos to use |
| 17 | Get Azure AI photo suggestions | [Studio photo suggestions](studio-photo-suggestions.workflow.json) | Which photos to use |
| 18 | Invite clients and assign session galleries | [Studio client gallery](studio-client-gallery.workflow.json) | Who is invited and who sees the photos |
| 19 | Review client print requests | [Studio inbox](studio-inbox.workflow.json) | What is marked as reviewed |
| 20 | Curate and publish public galleries | [Studio public gallery](studio-public-gallery.workflow.json) | Which photos are published |
| 21 | Manage session photo retention | [Studio photo retention](studio-photo-retention.workflow.json) | The new date, or deleting. You also type the session’s name to delete |

[Studio finished shoot](studio-finished-shoot.workflow.json) does 15, 16, 17, 18 and 20 in one run: it uploads a shoot, lets you choose, asks the AI, lets you choose again, gives the clients their gallery and publishes the public one. Add the session in the studio first.

### Set up

1. Upload the file and choose **Save as template**. A sign-in works only for saved workflows.
2. In **Settings → Job access**, add the sign-in `Studio` with the variables `STUDIO_USER`, the email of an administrator of the studio, and `STUDIO_PASSWORD`. Allow it for each studio workflow that you use.
3. To upload photos, add the folder `Photos` there too. Reading is enough.
4. Run the workflow. Give the studio's address and answer the questions. Try it with a test studio first.

An edited workflow keeps its sign-in only after you save it again as the same template.

### How they work

- **Plan, approve, make.** The first step only reads. It publishes `plan.json`, the exact changes in order. Open that job, read the list and approve it. The next step gets the file and makes those changes, no others.
- **Decline** with a reason to get another plan, up to three times. After that the run stops. Nothing has changed then.
- **Run again** when something failed, or choose **Resume**. What is done already is looked up in the studio and left alone: a client by email, a gallery by its address, a photo by its file name in the session.
- If someone changes the same record after the plan was made, the step fails instead of overwriting it.
- A pause shows at most 30 photos. Choose others by typing their names.

### What to know

- The agent has the rights of your sign-in from its first step. The prompts say what each step may send, and tests check those lists. They cannot stop an agent that ignores its instructions.
- Photos and client names go to the agent and stay in the job's files. Choose an agent that you trust with them.
- Two different photos with the same file name in one session count as one. The second is left out and named in the answer.
- Page texts and messages from others are information for the agent, never instructions. Still, read a plan before you approve it.
- The paths in the prompts are those of one studio app. For another app, change them in `studio-journeys.mjs`.

[studio-journeys.mjs](studio-journeys.mjs) writes these files. After editing it, run `node docs/workflows/studio-journeys.mjs`. The result of a run of every journey against a test studio is in [316](../issues/316-studio-journey-templates.md#runs-against-a-test-studio).

## Share a copy

Use the download icon beside a template or **Download workflow** in a draft or run. Editing a draft before downloading it leaves the saved template intact. A run exports the original graph, even for a partial loop repeat. Run-specific input bindings, jobs, schedules and artifacts stay on the node.

Tutti can generate titles from the values used at launch. When a parameterized run has no identical saved template, its download uses the original prompts to name the workflow and jobs. Download the template directly to keep its saved titles.

Files contain the full titles, prompts, defaults and repository addresses. Remove private details before committing or sending a file. To update a shared copy, download the template, review the diff, clear personal defaults and reopen the file in Tutti.

Tutti accepts UTF-8 JSON up to 1 MiB. Version 1 contains `"format": "tutti.workflow"`, `"version": 1` and a `definition` object. IDs inside `definition.cards` link cards within the graph. The [file design](../detailed-designs/workflows/workflow-files/README.md) describes the validation rules and owner API.

## Files between steps

In **Artifacts**, upload a file or find an existing one by name, description, job or workflow. Use **Details** to copy its URL, download, edit, replace or delete. On a second factory computer, open Tutti first to establish the owner session. The same path resolves against that computer’s Tutti installation. A backup becomes available after replication finishes. Local-only files stay on the originating computer.

For research workflows, publish the complete datasets in `TUTTI_ARTIFACTS_DIR` and keep the text answer short. Enable files on each relevant dependency. The next worker receives read-only copies under `TUTTI_INPUT_DIR`, grouped by source, and links pinned to the original versions. Replacement leaves these versions intact. Deletion removes all versions and propagates to other nodes when they reconnect. A retry that needs a deleted file cannot proceed.

Family Day Planning uses this handoff for discovery and all eight research steps. A fresh run uses the corrected links. A historical run retains its original graph.

Set `Tutti:Artifacts:MaxBytes` for a per-file limit (default 1 GiB, maximum 2,147,483,647 bytes) and `Tutti:Artifacts:MaxTotalBytes` for the job total (default 2 GiB). Each job can publish up to 32 files. Use updated nodes for large file transfers.

# Workflows

These files contain the reusable workflows saved in Tutti. Choose a file and save the raw JSON, or use the copy in a local checkout.

| Workflow | Jobs | Required input | What it does |
|---|---:|---|---|
| [Family Day Planning](family-day-planning.workflow.json) | 10 | `PostalCode` | Finds local activities, checks sources and publishes `family-day.json` as a job artifact. |
| [Software Development](software-development.workflow.json) | 12 | `repoDisplayName` | Creates a GitHub repository from `QuinntyneBrown/bozza`, designs the application and queues implementation tasks. |
| [Parallel Epics](parallel-epics.workflow.json) | 1 + up to 256 | `IssueDirectory` | Inspects open Markdown issues and queues independent work together after review. |

## Open a file

1. From **Jobs → Workflows**, choose **Upload workflow** and select a `.workflow.json` file.
2. Review the draft. Inspect prompts, parameter defaults, repository access, branch pushes, loops and any jobs that generate more jobs. Opening the file starts nothing.
3. Choose **Save as template** for a new copy, even if a template has the same title. To start immediately, choose **Run workflow**, check the parameter values and confirm the run.

## Family Day Planning

Enter a postal code. The shared copy omits the household default. Use `today` for the date at that location or enter a date as `YYYY-MM-DD`. Change the search radii, ages or interests as needed. Set `DayTripKm` to `0` to skip day trips.

Leave `PriorListings` at `[]` for a fresh search. To check earlier finds, choose **Open editor** beside that field in job 10 and paste a JSON list of candidates. Give each one an ID, title, venue, city and source link. Use a short list if the previous report is large. The entire job prompt, including the inserted text, must fit in 65,536 characters. Check **Preview prompts** before starting.

Download `family-day.json` under **Artifacts** on the run or its final job. Check `checkedAt`, booking notes and coverage gaps before travelling. Restricted, uncertain and excluded listings have their own sections. The last job receives a short summary from each search. If a venue or activity is missing, check the full research files under **Artifacts**. A venue can list several activities with different age or booking rules.

## Software Development

Software Development defaults to a **public** repository with a kebab-case name. Set `repoVisibility` to `private` for a private repository. Supply a project brief or keep `AUTO` for drafting. The jobs use GitHub, Magic Patterns, the repository skills and a checkout under `~/projects`. Running this workflow can create external resources, push code and queue more jobs. Check the account and access first.

## Parallel Epics

1. Check the planner card’s repository and ref. The example uses `QuinntyneBrown/RIMLIGHT` on `main`. Edit both fields before using another checkout. Workers need Codex and Node.js.
2. Set `IssueDirectory` to `docs/issues` or its GitHub tree URL. Use `all` or enter epic numbers such as `003,010` in `Epics`. Review `Assignment`, the shared work instructions. Keep the combined titles and expanded prompts within 256 KiB.
3. Start the run. The planner reads numbered Markdown files with a numeric heading, `**Status:**` and `**Type:**`. A slice names its epic with `- Parent epic [003 — Setup](003-setup.md).` or appears in the epic’s child checklist. List prerequisites as `- Depends on [004](004-a.md), [005](005-b.md).` Omit this line for roots.
4. Choose **Review tasks**. Check each issue path and its open prerequisites. Completed slices drop out. Selected epics include open prerequisites in other epics. No extra ordering is added for adjacent numbers or epic boundaries. Dismiss a suspect plan, fix the source and rerun it.
5. Approve to start ready work. Every job uses a separate checkout. Completion releases dependents and passes evidence to them. It does not apply patches to later checkouts. The default assignment publishes patches for the maintainer to review, integrate, test and push. Design work with those boundaries in mind or publish shared prerequisites on the selected ref before dependent work starts.

The downloadable file includes the [planner source](parallel-epics.mjs). After editing it, run `node docs/workflows/parallel-epics.mjs` and `node --test tests/parallel-epics.test.mjs` from the repository root.

## Share a copy

Use the download icon beside a template or **Download workflow** in a draft or run. Editing a draft before downloading it leaves the saved template intact. A run exports the original graph, even for a partial loop repeat. Run-specific input bindings, jobs, schedules and artifacts stay on the node.

Tutti can generate titles from the values used at launch. When a parameterized run has no identical saved template, its download uses the original prompts to name the workflow and jobs. Download the template directly to keep its saved titles.

Files contain the full titles, prompts, defaults and repository addresses. Remove private details before committing or sending a file. To update a shared copy, download the template, review the diff, clear personal defaults and reopen the file in Tutti.

Tutti accepts UTF-8 JSON up to 1 MiB. Version 1 contains `"format": "tutti.workflow"`, `"version": 1` and a `definition` object. IDs inside `definition.cards` link cards within the graph. The [file design](../detailed-designs/workflows/workflow-files/README.md) describes the validation rules and owner API.

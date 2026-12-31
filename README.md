<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/tutti-logo-dark.svg">
    <img alt="Tutti" src="docs/assets/tutti-logo-light.svg" width="290">
  </picture>
</p>

<p align="center">
  <strong>A peer-to-peer software factory for autonomous coding agents.</strong>
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-blue.svg"></a>
  <img alt="Node 20+" src="https://img.shields.io/badge/node-%3E%3D20-brightgreen.svg">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-backend-512BD4.svg">
  <img alt="Angular" src="https://img.shields.io/badge/Angular-frontend-DD0031.svg">
</p>

## Overview

Tutti turns the computers on one local network into a single software factory.
Each computer runs a Tutti **node**: a .NET background service with a local API,
an encrypted peer-to-peer mesh over UDP multicast, a job worker that drives a
local agent CLI (`claude`, `codex`, `agy` or `copilot`), and an Angular web UI. Nodes pool their
capacity to run coding-agent jobs.
There is no central server and no shared database: the nodes together hold the
factory's state in a replicated job ledger.

## Table of Contents

- [Features](#features)
- [Getting started](#getting-started)
- [Usage](#usage)
- [Repository layout](#repository-layout)
- [Documentation](#documentation)
- [Contributing](#contributing)
- [Security](#security)
- [License](#license)

## Features

- **Serverless factory** – nodes discover each other and share work over the LAN.
- **Replicated job ledger** – an append-only event log gives every node the same job state.
- **Durable jobs** – Queued → Running → Succeeded/Failed, with heartbeats, liveness and deduplication.
- **Capability matching** – jobs run on nodes that advertise the tools and agent profiles they need.
- **Live web UI** – real-time updates over Server-Sent Events.

## Getting started

### Supported versions

See [`.agents/support-policy.yaml`](.agents/support-policy.yaml) (draft pending owner approval) for the full support policy and reasons:

- **Node.js:** 22 LTS (proposed bump from `package.json` `>=20`; Node.js 20 reached EOL in April 2026)
- **.NET:** 10.0 (`backend/global.json`)
- **Browsers:** last 2 evergreen versions of Chrome, Edge, Safari, and Firefox
- **Operating systems:** Windows 11, macOS 14 (Sonoma) or newer, Ubuntu 22.04 LTS (systemd user services)
- **Agent CLIs:** current `claude`, `codex`, `agy`, and `copilot` releases
- **Tutti peers:** current minor and previous 1 minor release

### Prerequisites

- [Node.js](https://nodejs.org/) 20 or later
- [.NET SDK](https://dotnet.microsoft.com/download) (version in [`backend/global.json`](backend/global.json))
- At least one of the agent CLIs below, installed and signed in as the user running Tutti

### Install and test

```bash
git clone <repository-url> tutti
cd tutti
npm ci --prefix frontend          # Angular dependencies
npm test                          # 371 pre-push checks across all four layers
npm run test:full                 # all automated checks, including longer scenarios
npm run test:manual               # issue 252 claim and rotation diagnostics
node scripts/test.mjs dotnet      # one suite, filtered by name
```

### Automatic source updates

Running the source installer from `~/projects/tutti` on macOS or Linux, or `C:\projects\tutti` on Windows, installs a background check for the signed-in user. Run `installer/macos/install.sh`, `installer/linux/install.sh` or `.\installer\windows\install.ps1` once on existing installations. Use `--no-https` on a Mac with an externally managed gateway.

Mac and Windows source installs also install the .NET global tool `QuinntyneBrown.Tutti.Cli` from the local build. Open a new terminal, Command Prompt or PowerShell in any directory and run the following command.

```sh
tutti update-status
```

In **Settings → About**, Updates compares the running version with the latest VERSION on origin/main. Watcher reports scheduler health separately. Reopen Settings for a fresh check. **Open update terminal** opens the standard source checkout on macOS or Windows with `tutti update-check` ready to edit. Press Enter to fast-forward and deploy. If the commit is already recorded as deployed, the CLI prints its hash. Run `tutti update-check --force` from a clean main checkout to rebuild and restart that same commit. Running jobs may restart. On Linux, run the command from `~/projects/tutti` manually.

After deployment, use **Refresh UI** beside Full screen in desktop or tablet mode. The current page picks up the deployed UI without leaving full screen. Save edits first because unsaved input can reset. If the node is unavailable, try Refresh UI again once it returns.

A healthy watcher is usually idle between checks. Exit code 0 means a check is running or the scheduled watcher last succeeded. A nonzero result means the last check failed or the scheduler cannot confirm a healthy watcher yet. This command needs no token and never fetches or deploys code. Use `dotnet tool list --global` to inspect the installed version.

**Only use a trusted origin.** Every minute, the installed CLI fetches `origin/main` using the user's noninteractive Git credentials. A new commit triggers a fast-forward, build and forced restart. All running jobs on this computer are interrupted and requeued at restart, so work with external side effects may run again. Other computers update independently.

The checkout must be on clean `main` without unpublished commits. A failed fetch or build retries on the next check. For an immediate check with the installed settings, run `launchctl kickstart gui/$(id -u)/to.tutti.source-watch` on macOS, `systemctl --user start tutti-source-watch.service` on Linux or `Start-ScheduledTask -TaskName "Tutti Source Watch"` in PowerShell. To pause automatic checks, unload the Mac LaunchAgent `to.tutti.source-watch`, stop the Linux user timer `tutti-source-watch.timer` or disable the Windows scheduled task **Tutti Source Watch**. The platform uninstaller removes the schedule.

## Usage

### Check an agent on this computer

After creating or joining a factory, open **Settings → Agent priority** (or **Agent** for one profile). Expand **Setup details** for the computer name, next step and official guide. Install the CLI and complete account setup with the provider on that computer. Select **Check again** to refresh all agents without saving your edits.

**Ready** means the agent confirmed its account. **Installed · account unverified** means Tutti found the CLI but cannot confirm the account. Check it in the agent itself. You can still submit work to other computers. **Accept jobs** is a separate choice. Expand **Advanced settings** to change the model or time limits.

### Local telemetry and commands

The node sends [telemetry](docs/telemetry.md) to UDP `127.0.0.1:47702` every 50 ms, even when no client is running. Bind a local receiver to that port. Send [commands](docs/commands.md) to UDP `127.0.0.1:47703` and read replies on the sending socket. Use the node UUID in the telemetry header. Configure an [operator key and permitted commands](docs/detailed-designs/telemetry/observe-and-command/README.md) before requesting execution. No permissions are granted by default.

To override routing, set `Tutti__Telemetry__Destination` and `Tutti__Telemetry__Listen` in the node's environment and restart. Setting either endpoint replaces the default pair. An omitted direction stays disabled in a custom configuration. Set both to `off` to disable UDP telemetry and commands. Keep external routes on a protected network because telemetry is unencrypted.

### Generate job titles

**New job** starts with just **Prompt**. Under **Settings → New jobs**, turn on
**Enter my own title** and select **Save**.
This is off by default and applies to all new jobs in this browser.

Tutti generates titles using the on-device
[Prompt API](https://developer.chrome.com/docs/ai/prompt-api) (Gemini Nano in
Chrome). If offered, choose **Set up Prompt API** to download the model.
You can keep queuing jobs during setup.

If the model is unavailable, fails or takes over five seconds, Tutti uses a
short prompt excerpt for the title. The confirmation shows the title and its source.

On Jobs, look below the title for the GitHub owner and repository. Tutti uses the selected repository first, then checks the prompt for an unambiguous GitHub URL or local checkout when no repository was selected.

Expand **More options** to change priority, repository, branch or tag, required
capabilities, dependencies, attempts or branch publishing. Collapsing the
options keeps your edits.

### Build a workflow

Open **Workflows → New workflow** from Jobs. Enter a prompt and select
**+ Job** to add another card, or drag it onto the canvas. Drag the plus on
a card to the next job. You can also click the plus and select the target,
or edit **Runs after** on the target. A job waits for all its predecessors.
Independent jobs can run in parallel.

Drag cards or use the arrow keys to move them. **Arrange** lays them out in
dependency order. The title preferences under **Settings → New jobs**
also apply here. With automatic titles, Tutti names the workflow from its prompts.

Select **Run workflow** to queue the graph. Select a card and **View job**
to follow its output, or **Use as draft** to start another run. The originating
computer keeps the workflow and its layout until it leaves the factory.
Jobs use the usual factory queue. A workflow accepts up to 32 cards and a
1 MiB submission.

### Pause for owner action

1. In the workflow editor, select the plus on the job that should finish first, then **+ Pause**. Write what you need to do in **Instructions**.
2. Select the plus on the pause, then **+ Job** to connect the next job. You can also set **Runs after** on existing cards. A pause with no predecessors starts immediately. Only connected steps wait.
3. For an alert, select **Email me when paused**. Under **Email settings**, enter your address, SMTP host, STARTTLS port (usually 587), username and app password. Select **Save email settings**. The same address sends and receives alerts for this computer. The account stays in local credential storage. Templates and downloads keep only the email choice.
4. Select **Run workflow**. You can close the browser. When the pause is ready, select **Open workflow** in the email on the computer that started the run or find the **Paused** run in **Workflows**. Follow the instructions and select **Continue**. Opening the link alone leaves the run paused.

The [Tutti email](docs/detailed-designs/workflows/send-branded-email/preview.jpg) shows the workflow name and step. Instructions and job output stay in Tutti. The message includes its artwork and a plain-text version with the same link.

If delivery fails, check **Email settings** and select **Retry email**, or continue when ready. A pause uses no worker slot. Completed jobs keep their results and independent branches can run. Scheduled and looping workflows skip repeats while waiting.

Try the [Pause for Review example](docs/workflows/pause-for-review.workflow.json) with **Workflows → Upload workflow**.

### Save a workflow template

Choose **Save as template** to keep the prompts, settings, layout and
connections without queuing work. Open a template from **Workflows** to
edit a copy. **Run workflow** starts fresh jobs, **Update template** replaces
the original and **Save as new** keeps both. Deleting a template leaves
previous runs intact. Templates stay on this computer until you delete
them or leave the factory.

### Upload or download a workflow

In **Workflows**, choose **Upload workflow** and select a JSON file up to
1 MiB. Tutti opens an editable draft. Review the prompts and repository
settings, then choose **Save as template** to keep a new copy or **Run
workflow** to start it. Try the [example workflows](docs/workflows/README.md).

Use the download icon beside a template, or **Download workflow** in the
editor or on a run. Files include prompts and defaults. Check for private
information before sharing.

### Choose values for each run

Open **Workflow parameters** above the canvas for a shared input, or
**Job parameters** on a card for an input specific to that job. Select
**Add parameter**, enter a name and optionally give it a default. Select a
name below the prompt to insert it at the cursor. For example, a prompt
can read `Test {{project}} downloads as {{job.format}}`. Renaming a
parameter updates its references.

**Run workflow** asks for each value once. Keep or replace the defaults,
fill in any blanks, then select **Preview prompts** or **Start run**.
A loop keeps the values for that run. **Use as draft** restores the
placeholders and saved defaults. With no parameters, **Run workflow**
starts immediately.

For a long value, select **Open editor** beside its name. Type or paste
into Monaco, or use **Ask Gemini Nano** to request a draft. For example,
enter “Draft a product brief for an online store selling handmade pottery.”
Select **Draft** or **Download and draft**, then edit the result. Drafting
uses the browser’s [Prompt API](https://developer.chrome.com/docs/ai/prompt-api)
on this device. You can still edit manually when the model is unavailable.

**Apply** updates just this run’s input. **Cancel** discards the editor
changes. Check **Preview prompts** before starting. Each completed prompt,
including all inserted text, must fit within 65,536 characters.

Values become ordinary text in job prompts and can reach other computers
in the factory. Keep secrets out of these fields.

### Run a workflow with the wizard

Choose **Run workflow with wizard** beside **Run workflow** to answer one
question at a time. Existing templates with parameters work immediately.
**Where it’s used** shows the relevant parts of the prompts. **All questions**
lets you jump to an input or review the defaults. Check **Preview prompts**
and select **Start run** when you’re ready. With **Schedule for later** on,
choose **Schedule workflow with wizard**.

For help on a supported browser, choose **Explain**, **Suggest answer** or
type a question and select **Ask**. Gemini Nano runs on this device. Only
**Use suggestion** inserts the proposed text. You can undo it or edit it.
The wizard also works without a model.

To write your own questions, add workflow, job or pause parameters, then
select **Configure wizard** above the graph. Reorder them, add a hint,
tooltip or example, and select **Apply**. Save or update the template to
keep the changes. See the [wizard guide and file example](docs/workflows/README.md#configure-a-wizard).

### Repeat work on a schedule

Add a **Loop** card and enter a prompt and an interval such as
`every half hour`. Check the duration and source shown below the field.
Tutti asks [Chrome’s Prompt API](https://developer.chrome.com/docs/ai/prompt-api)
for the duration and can parse common durations locally. Use a fixed
interval from one minute to 365 days. Calendar dates and times of day
are unsupported.

**Repeat** defaults to the loop and the jobs connected after it. You can
also repeat only the loop prompt or the entire workflow. **Run workflow**
runs the full graph immediately. Later runs keep the original results for
prerequisites outside the repeated group. Each workflow can have one loop.

The originating computer keeps time while the browser is closed. It skips
ticks while a previous run is active and makes at most one catch-up run
after downtime. Use **Stop loop** on the run or in **Active loops** to end
the schedule. Jobs already in the queue can still finish.

### Create jobs from a task list

On a job or loop card, select **Create jobs from tasks**. For example, enter
“Write a test plan in `tests.md` and return one task per test case.” Tutti
gives the agent a JSON schema for the task list in `TUTTI_OUTPUT_FILE`.
Any project file you request is separate from that list.

**Automatically** queues up to 20 jobs when the generator succeeds. Select
**After review** to inspect the titles and prompts first. In the run,
choose **Review tasks** to queue the list or dismiss it. An invalid list
creates no jobs. Each task needs a title (up to 200 characters) and
a self-contained prompt (up to 8,192 characters). An example output file
contains one task.

```json
{
  "tasks": [
    { "title": "Check rounding", "prompt": "Test invoice totals with per-line rounding." }
  ]
}
```

Follow the generated jobs under their parent on the run page. Each starts
after its parent and uses that job’s repository, ref and branch publishing
setting. Existing connections stay as drawn. A loop waits for pending
reviews and generated jobs before repeating. Templates keep the generator
setting and start with a fresh list.

### Run issues from several epics

Open [Parallel Epics](docs/workflows/README.md#parallel-epics), check its repository
and ref, and enter the issue directory. Choose `all` or a comma-separated list
of epic numbers. The first job inspects the checkout and lists each issue’s open
prerequisites for review. Ready jobs can run at the same time, across epics.
Parallel Epics checks each submitted artifact, schedules an independent review,
retries rejected work up to twice per round and waits for an integrated build
check. Use the run’s **Review tasks** action for exhausted attempts and to
release final verification. Unrelated work continues throughout.

To build your own generator, put `@issue-graph` alone on its first line.
Each task must then include a positive integer `id` and an `after` array of
direct prerequisite IDs. Use `[]` for a root. A line containing `@each-issue`
starts instructions to append to every child. Tutti validates up to 256 tasks
and 31 prerequisites per task together before creating jobs. Unknown IDs,
repetitions and cycles reject the batch. See the [graph format](docs/detailed-designs/workflows/generated-jobs/README.md).

### Install Tutti and go full screen

Open Tutti in Edge or Chrome at `https://tutti.local` (or `http://localhost:7700`). Choose **Settings**, then **About**, then **Install Tutti**. Tutti then opens in its own window. The option appears only while the browser offers installation; Safari and Firefox do not. The app stores nothing offline. If Tutti on this computer is stopped, the window says **Can't reach Tutti on this computer**; choose **Try again** once it runs.

On a desktop browser, the **Full screen** button beside the theme toggle in every header enters and leaves full screen. Escape also leaves it. Phones and tablets do not show the button. See [L2-266](docs/specs/L2.md#l2-266-installable-progressive-web-app) and [L2-267](docs/specs/L2.md#l2-267-full-screen-on-desktop).

### Download a job's files

Open the job or its workflow run. Under **Artifacts**, choose **Download** beside a file.
The run groups files by the job that created them, including generated tasks.
Files stay on the computer that ran the job after Tutti cleans up its workspace.
If that computer is offline, bring it online and select **Try again**.

Ask the agent to save final files directly in `TUTTI_ARTIFACTS_DIR`. For example,
`cp report.csv "$TUTTI_ARTIFACTS_DIR/report.csv"` publishes a report. A job can
publish 32 regular files, up to 16 MiB each and 32 MiB total. Use distinct names
and leave out folders, links, secrets and private working files. Invalid files
fail the job. A failed job can still publish diagnostics on a normal exit.
When a successful job saved a JSON object or array without publishing a file,
Tutti offers that answer as `result.json`, including for earlier runs.

### Choose an agent for a job

In **Settings**, use **Check again** to see which CLIs Tutti can run. The
version probe checks installation. Sign in to the CLI separately before
running a job. For Copilot, install the standalone CLI even if VS Code
already provides a `copilot` launcher.

| Agent | Required capabilities | Executable override |
| --- | --- | --- |
| [Claude Code](https://claude.com/claude-code) | `agent:claude` | `TUTTI_AGENT_CLAUDE_BIN` |
| [Codex CLI](https://developers.openai.com/codex/cli/) | `agent:codex` | `TUTTI_AGENT_CODEX_BIN` |
| [Google Antigravity CLI](https://antigravity.google/docs/cli/headless/) | `agent:agy` | `TUTTI_AGENT_AGY_BIN` |
| [GitHub Copilot CLI](https://docs.github.com/en/copilot/how-tos/copilot-cli/set-up-copilot-cli/install-copilot-cli) | `agent:copilot` | `TUTTI_AGENT_COPILOT_BIN` |

Enter one capability under **Required capabilities** when creating a job,
or send `"requiredCapabilities": ["agent:agy"]` in the job request.
Without a required agent, this computer uses the first installed profile in
**Settings → Agent priority**. Codex comes first by default, followed by Claude
and custom profiles in name order, then Antigravity and Copilot. Drag the grip
or use the arrows and select **Save** to change the order on this computer.
An explicit requirement such as `agent:claude` always takes precedence.
If a CLI is missing from the node's PATH, set its override to the executable
path and restart the node. On Windows use a native `.exe`.

To switch this computer to Codex, run `node scripts/switch-provider.mjs` from
the repository while Tutti is running. To switch again, pass an available
profile name, for example `node scripts/switch-provider.mjs claude`. Set
`TUTTI_NODE_PORT` if the local node uses a port other than 7700.

The command checks availability, saves priority and verifies the capabilities
the node announces to peers. For Codex, `agent:codex` means available and
`label:default-provider-codex` means preferred. The command manages labels
starting with `default-provider-` and keeps the other agents in order.
Use the command for future switches so the label stays current. Changing
priority in Settings alone leaves the label unchanged.

Set each agent's model and timeout independently in **Settings**. A blank
model uses the profile default, which defers to the CLI for Codex, Antigravity
and Copilot unless configured otherwise. For Git publication, use an owner
repository job with `git:publish` or an owner workflow with
[`@github-checkpoints`](docs/workflows/README.md#publishing-to-github).
Built-in Codex runs these jobs with `danger-full-access`. This gives the
agent the signed-in account’s filesystem and network access. Use trusted
repositories, prompts and computers only. Other Codex jobs keep
`workspace-write`. Antigravity runs in auto mode and Copilot uses assisted approval
with file writes allowed. Both request command sandboxing. Check job logs
for any actions the CLI denied during unattended execution.

### File and review issues

When a job finishes as Failed, the worker files one numbered Markdown report.
It includes the job and worker IDs, time, attempts, cause, exit code and a
redacted summary. Automatic retries do not open reports.

From the owner session at `https://tutti.local`, send a JSON request to
`POST /api/issues` with the session cookies and the `X-CSRF-Token` header
set to the value of the `__Host-Tutti-CSRF` cookie.

```json
{"title":"Checkout failed","description":"The worker could not fetch the selected ref."}
```

The response is 201 with a Location header and a JSON `url`. Use
`GET /api/issues` to list report URLs and GET a URL to read its Markdown.
Client tokens cannot access these endpoints.

Reports stay in `issues` under the node data directory, even after job history
is cleared. To use the Issues Viewer, set `Tutti__Issues__Directory` to the
absolute path of a writable Tutti checkout’s `docs/issues` before starting
the node (source installers configure this automatically when installing from
a Git checkout). When `Tutti__Issues__Directory` points inside a Git checkout,
newly filed failure and owner reports are automatically committed (with
`--no-verify` so `VERSION` and local deploys are unaffected) and pushed to
`origin/main` from an isolated temporary worktree without touching your working
tree or staged changes. Set `Tutti__Issues__AutoPublish=false` to disable
automatic commits and pushes. If the folder or remote is unavailable, the node
logs the error and retains the local report and job outcome.

### Issues Viewer

```bash
npm run issues      # Issues Viewer on http://127.0.0.1:4321
./scripts/deploy    # permanent macOS host at https://issues.<hostname>
```

See the [Issues Viewer design](docs/detailed-designs/developer-tooling/issues-viewer/README.md)
and [hosting on macOS](docs/hosting-macos.md).

### Automatic recovery of silent workers

Automatic lease expiry is off by default. A network interruption alone leaves remote jobs running, even if the worker never returns. Workers still send heartbeats every five seconds. Explicit job time limits, cancellation and local restart recovery still apply.

To enable expiry, set `Tutti__Lease__TimeoutSeconds` to a positive whole number of seconds in each node’s environment and restart the nodes when idle. For example, `120` allows two minutes of silence and `20` restores the previous interval. Both the heartbeat and an announcement listing the job must be stale before recovery can proceed. Set `0` or remove the variable to turn expiry off. Invalid values disable expiry and log a warning.

Upgrade every member and use the same value on each one. An older or differently configured observer can still expire jobs.

## Repository layout

| Path | Contents |
| --- | --- |
| [`backend/`](backend/) | .NET node service and tests |
| [`frontend/`](frontend/) | Angular web UI and component library |
| [`tools/`](tools/) | Developer tooling, including the Issues Viewer |
| [`docs/specs/`](docs/specs/) | L1/L2 requirements |
| [`docs/detailed-designs/`](docs/detailed-designs/) | Detailed designs |
| [`docs/design-system/`](docs/design-system/) | Design system |
| [`docs/issues/`](docs/issues/README.md) | Numbered Markdown issues |
| [`docs/workflows/`](docs/workflows/README.md) | Workflows ready to upload |
| [`docs/client-api/`](docs/client-api/README.md) | The client API reference and its OpenAPI document |
| [`docs/adr/`](docs/adr/) | Architecture decision records |

## Documentation

- [Requirements](docs/specs/)
- [User journeys](docs/journeys.md)
- [Detailed designs](docs/detailed-designs/)
- [Definition of done](docs/definition-of-done.md)
- [Client API](docs/client-api/README.md): send jobs to Tutti from your own programs, with [`openapi.yaml`](docs/client-api/openapi.yaml)

## Contributing

Contributions are welcome. Read the [contributing guide](CONTRIBUTING.md) and
follow the [code of conduct](CODE_OF_CONDUCT.md).

## Security

To report a vulnerability, see [SECURITY.md](SECURITY.md). Do not open a public issue.

## License

Licensed under the [MIT License](LICENSE).

# User journeys

| Code | Name | Description | Effort (days) | Complete |
| --- | --- | --- | --- | --- |
| J01 | Track implementation progress | Browse issues, slice progress and linked specs in the Issues Viewer | 4.5 | 100% |
| J02 | Create a factory | Start a new factory on this computer and get a join code | 6.5 | 100% |
| J03 | Join a factory | Enter a join code; computer finds peers over encrypted multicast and regains readiness after clock correction | 23 | 100% |
| J04 | Leave a factory or rotate its secret | Remove this computer, or issue a new secret to members | 6.5 | 100% |
| J05 | Configure this computer | Set name, slots, labels, agent priority, per-provider model tiers and optional agent run timeouts. Switch and advertise the preferred provider by command | 19 | 100% |
| J06 | Consent to accept jobs | Owner allows or pauses agent work on their computer | 2.5 | 100% |
| J07 | Submit a job | Choose a repository by name, select an optional tier without setup prompts, set or generate the title, save/edit/exchange/run job templates with parameters and wizard help, open the full-page master-detail job editor with Monaco and virtualized template browsing, and queue work on this computer only or across the factory. Reuse active duplicates within that scope | 38 | 100% |
| J08 | Run a job on a free computer | A capable peer checks sign-in before claiming work, matches requested model tiers, runs Claude Code, Codex, Antigravity or Copilot with full permissions (no sandboxing) and the tier's resolved model in an isolated workspace, delivers large Codex inputs, handles Windows tool crashes unattended, checks publication access with the user’s Git settings, publishes Git commits from any built-in agent, reports missing Git sign-in, fails explicitly blocked answers and verifies implementation commits. An agent reaches its usage limit overnight: the node checks quota on startup, work moves to the next agent across restarts and returns when quota recovers. | 34 | 100% |
| J09 | Watch the job board live | See jobs move through Blocked, Queued, Running, Done and Failed in real time, search, see target repositories, filter by computer, sender and how recently a job failed, with Wi-Fi name, CPU and latency parity. Toasts dismiss themselves after 5 seconds. Drag the factory page dividers and keep the panel sizes. Start Jobs and Activity on this computer and filter them independently. Keep the desktop header in view | 38.75 | 100% |
| J10 | Follow a job's live output | Stream output and read job details, model tier and resolved model, and prompts on any screen, create follow-ups by outcome. Open a running job: see what the agent does now, its session and what it has used. See which GitHub repository a job works on and open it. | 17.5 | 100% |
| J11 | Cancel or retry a job | Stop a queued or running job, or rerun a failed one | 5 | 100% |
| J12 | Run a multi-stage pipeline | Dependent jobs and whole workflows run in order unattended across all four chaining combinations (job/workflow after job/workflow) | 9 | 100% |
| J13 | See the factory's computers | View computers on the network ring and table: capabilities, load, latency, online status even with one-way multicast or heartbeat-only activity | 9.5 | 100% |
| J14 | Recover interrupted jobs | Recover jobs independently on a shared worker within the attempt limit, protect active workers during observer outages and retain interrupted checkouts. Keep successful and failed jobs closed when late heartbeats arrive, diagnose lease expiry and allow catch-up after each disconnect. Opt into remote lease expiry. Run each Codex tier and Claude Frontier with the correct provider model. Review a refused Codex prompt before another attempt. Correct an unsupported local Codex model without waiting for repeated failures. Let a job whose agent crashed or whose checkout failed try again by itself, up to its attempt limit. An agent hangs at night: Tutti stops it and tries the job again. A computer restarts three hours into a job: the job goes on where it stopped. | 18.5 | 100% |
| J15 | Stay in sync through network drops | Keep working offline, sleep or partitioned; reconcile on reconnect, rejoin after rapid Wi-Fi changes, repair sequence gaps, one-way links and stalled sync. Keep the configured network pin across adapter loss. Run a job for hours: the ledger stays small and quick. | 28.5 | 100% |
| J16 | Install the node service | Run Tutti as a background service at https://tutti.local on Windows, macOS and Linux, keep a free Windows loopback address when port 443 is taken, locate native Windows Codex and test the installer while the worker stays online, preserve external Mac gateways, verify upgrades and isolate installer and network fixtures. Leave a laptop running overnight: it stays awake while a workflow has work, and says in Settings what for. Commit to `main` while jobs run: the update waits for them, and Settings shows which. Source installs follow origin/main automatically and interrupt local jobs when deploying remote changes. Check watcher health and prepare a manual upgrade from Settings. Diagnose skipped checks and repeat a deployment. | 32.5 | 100% |
| J17 | Diagnose the factory | Clear finished job history across paired computers. Review logs, job history, health and metrics. Diagnose blockers, export evidence, verify three workers, track restarts and return to Jobs from the page header. Monitor concurrent attempts, trace brief failures and direct nodes over UDP using the shared Station package with loopback defaults. See how much each workflow run finished between your interventions, and export it for 7 or 30 days. Separate dependency, dispatch and recovery delays. | 57 | 100% |
| J18 | Connect a client program | Owner creates, names, renames and revokes client tokens under Clients & network; a client signs in with its token | 7.5 | 100% |
| J19 | Run jobs from a client program | Client submits through the jobs endpoint or starts allowed saved job templates with an output format, schema and time limit, reads the output, cancels; sees only its own jobs; the Jobs page and the job's page show the client, its key and why no computer can take a job | 20 | 100% |
| J20 | Follow a client's job live | Event stream with the token in the header or address, resumed without missing events, or a signed callback when the job ends, retried, with its attempts on the job's page | 13 | 100% |
| J21 | Use Tutti from a phone, tablet or another computer | Owner turns on home network access; devices reach Tutti at the Mac's network name over a trusted certificate, from allowed web apps that can report sign-in failures | 15 | 100% |
| J22 | Run jobs with the tutti command | Submit jobs and start workflows or job templates (with an optional model tier), follow, wait for and cancel jobs from a terminal. Use the project skill to coordinate related jobs when native workflows are unavailable. Verify the source watcher from any directory with the global tool. | 12 | 100% |
| J23 | Build a client from the docs | Client API reference and tested examples for curl, Node.js and Python | 7 | 100% |
| J24 | Build and run a workflow | Start from the bundled Software Development template. Correct invalid experiment limits before dispatch, choose repositories by name, select workflow and per-step model tiers, connect jobs and nested workflows, run locally or across the factory, follow runs, save templates, upload and download workflows, edit multiline inputs on every platform, draft shared and per-job inputs locally, configure and run a wizard with on-device help, manage loops and review or queue generated jobs, run independent issues across epics, review submissions and verify the combined build, check readiness, require one agent and publish tested GitHub commits with optional five-minute limits, choose template steps, require skill-based checks and ATDD throughout Software Development, pause for owner action, receive an optional branded email in HTML or plain text and continue the run. Plan this repository’s own epics. A step fails: fix the cause, change its prompt if needed and resume the run from there. Accepted changes reach the target branch as they are approved, so later work builds on them. Allow the first list, some correction rounds and the final check before leaving; look only at what still needs you. Mark a step as optional, or let a repair job try once, so that one failure does not end the branch. Choose what to hear about. An email says when the run is over, or which step needs you and what to do. Set the most a run may use: hours, attempts or reported cost. At the limit it waits for you to raise it or stop. Let another program or the command line start a saved workflow and follow it. At a pause, approve, answer questions, choose photos, or send the work back with a reason. Check required destinations and use a folder on the computer that has it without publishing its path. Let a step of a chosen workflow sign in to an app without showing anyone the password. Let a step use an app through its own tools. Run a photography studio from shared workflows. Maximize the graph to see more of a large workflow. See at once what needs you, is running or just finished. Search, filter and sort runs, templates and schedules, or open one from the keyboard. Reconcile Family Day research from the complete files. | 100 | 100% |
| J25 | Manage artifacts | Retrieve published files from a job or its workflow run, including concurrent downloads from a delayed worker. Pass the files of one workflow step to the next. Manage uploaded files and distributed copies. | 17 | 100% |
| J26 | Schedule jobs and workflows | Choose a date, repeat hourly or weekly, schedule templated jobs, review schedules and stop future work from Jobs or Workflows | 7 | 100% |
| J27 | Use Tutti as an app | Install Tutti from a supporting browser, open it in its own window, enter and leave full screen on desktop, and see a plain message when Tutti on this computer cannot be reached. Hot reload the deployed UI without leaving full screen. | 5.5 | 100% |
| J28 | Use Tutti while exercising | Switch to tablet mode on a treadmill monitor or a bike. Enter or leave full screen in one tap from any tablet page, even while notifications appear. On the host computer, return to the desktop or open a terminal ready to start Claude in one tap. See what needs you, follow and retry jobs, say what the next job should do or start a saved job template and pick a model tier, answer a paused workflow, start a saved one with an optional model tier and read the state from across the room. Pair a tablet once with a code from Settings, Network, and remove it there. Refresh in place from the tablet controls without leaving full screen. | 23 | 100% |

## Stream C — Shared components

[234 — Faults and operational indicators](issues/234-cupola-operations.md) adds a live fault list with acknowledgement, shelving, permission checks and duplicate-submission protection around unchanged Table and DescriptionList, plus operational indicator composition with unchanged StatusStrip and form controls (3 days, 100% complete). No existing route or journey estimate changes.

[232 — Plans, Gantt charts and time lists](issues/232-cupola-plans.md) adds grouped plan swimlanes, Gantt progress bars, sortable/filterable time lists, activity editing and plan monitoring inspectors (3 days, 100% complete). No existing route or journey estimate changes.

[231 — Coordinated timeline and event tracks](issues/231-cupola-timeline.md) adds aligned time axes, resizable time-strip rows, event tracks, fixed/real-time modes and independent bounds (3 days, 100% complete). No existing route or journey estimate changes.

[230 — Image history with annotations and orientation](issues/230-cupola-imagery.md) adds chronological imagery playback, zoom/pan/filter controls, aligned region annotations and a heading compass (3 days, 100% complete). No existing route or journey estimate changes.

[229 — Flexible panes, tabs and safe linked views](issues/229-cupola-layouts.md) adds resizable multi-container layouts, sandboxed web page embeds with URL safety policy and link configuration around unchanged Tabs, Link and Button (3 days, 100% complete). No existing route or journey estimate changes.

[227 — Conditions, filters and summary widgets](issues/227-cupola-conditions.md) adds condition/criterion editing, derived values, filter inspection, test-data mode and condition-driven summary and status widgets (3 days, 100% complete). No existing route or journey estimate changes.

[226 — Dial and meter gauges](issues/226-cupola-gauges.md) adds configurable filled/needle dials, vertical/inverted meters and a gauge options inspector while keeping Meter unchanged (2 days, 100% complete). No existing route or journey estimate changes.

[225 — Bar, scatter and series displays](issues/225-cupola-charts.md) adds categorical bar charts, paired X/Y scatter plots and series display configuration with SwatchPicker and restore (3 days, 100% complete). No existing route or journey estimate changes.

[224 — Live plots and shared cursor](issues/224-cupola-plots.md) adds single/overlaid plots, series legends and synchronized stacked plots with pan, zoom, pause, gap handling and shared cursor (3 days, 100% complete). No existing route or journey estimate changes.

[223 — Latest value tables and autoflow](issues/223-cupola-latest.md) adds single/grouped latest-available-data tables and responsive flowing columns (2 days, 100% complete). No existing route or journey estimate changes.

[222 — Streaming telemetry table](issues/222-cupola-table.md) composes live row buffering, filtering, sorting, marking, column ordering and datum details around unchanged Table (3 days, 100% complete). No existing route or journey estimate changes.

[215 — Range sliders and palette swatches](issues/215-cupola-visual-controls.md) adds bounded range sliders and named palette swatches for image filters and chart series (2 days, 100% complete). No existing route or journey estimate changes.

[Notebook](issues/233-cupola-notebook.md) (3 days, 100% complete) lets workspace users record observations and inspect captured values. No application route or journey total changes.

[Dashboard time](issues/220-cupola-time.md) (2 days, 100% complete) lets dashboard users distinguish live and fixed ranges and track durations. No existing journey estimate changes.

[221 — Selection inspector](issues/221-cupola-inspectors.md) lets workspace users inspect readings, annotate items and bind conditional styles (3 days, 100% complete). No route estimates change.

[217 — Split workspace](issues/217-cupola-shell.md) gives future workspace users independent pane sizing and ordered status updates (3 days, 100% complete). Existing route estimates are unchanged.

[218 — Folder browsing](issues/218-cupola-browse.md) lets users preview a child and return to the selected row or card (3 days, 100% complete). No existing route or estimate changes.

[228 — Dashboard canvas](issues/228-cupola-canvas.md) lets authors arrange and review embedded views (3 days, 100% complete). Stream C library work adds no application route.

[216 — Object navigation](issues/216-cupola-tree.md) adds tree navigation and pane sizing for future workspaces (3 days, 100% complete). Existing journeys and estimates stay unchanged.

[213 — Numeric entry](issues/213-cupola-numeric-field.md) adds a reusable form control. No screen or journey changes. Effort 1 day, 100% complete.

[214 — Local field choices](issues/214-cupola-field-types.md) adds shared controls only (3 days, 100% complete). No user journey or estimate changes.

[Workspace search](issues/219-cupola-search.md) belongs to [Stream C](issues/STREAMS.md#stream-c--ui) (2 days, 100% complete). Users can choose an object or its annotation with a keyboard or pointer when a workspace supplies a search provider. J09 still filters the job board and keeps its existing estimate and completion.

[252 — Manual mesh diagnostics](issues/252-integration-test-skips.md) changes developer checks only (1 day, 100% complete). Product journeys are unchanged.

[253 — Pre-push checks](issues/253-test-runtime-and-count.md) changes developer checks only (3 days, 100% complete). Product journeys are unchanged.

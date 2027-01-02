# Agent profiles and CLI probe

## Overview

A node runs jobs by invoking a local agent CLI such as `claude` or `codex`. Before it can offer to run work it must know which agents are installed, where, and at which version, and it must start them without a shell so that a prompt can never become a command. This feature defines agent profiles, finds their executables, probes them periodically, and builds their argument lists safely.

- **agent profile** — a name, an argument template, a default model and an optional timeout (off by default; configurable 60-14,400 s, suggested 1800 s in Settings). Built-ins are `claude`, `codex`, `agy` and `copilot`
- **argument template** — a list of arguments in which `{prompt}`, `{model}` and `{workspace}` are replaced; each entry is exactly one argument
- **probe** — `<executable> --version` with an 8 s timeout, at start-up, every 10 minutes and on demand
- **process seam** — `IProcessRunner`, through which the node starts every child process (ADR-0002)

## Description

- **`AgentProfile`** (`backend/src/Tutti.Node/Agents/AgentProfiles.cs`) — every built-in profile launches with unrestricted permissions, no timeout by default (`Timeout = null`), and never passes `--sandbox`, `--assisted-approval`, `--allow-tool=...` or `--permission-mode`:
  - **Model tiers (`L2-311`)** — `ModelTier` defines four canonical tiers in order (`Frontier` / `frontier`, `DeepWork` / `deep-work`, `Balanced` / `balanced`, `Fast` / `fast`). Use [Codex model IDs](https://learn.chatgpt.com/docs/models) and the [Claude Frontier ID](https://platform.claude.com/docs/en/models/overview) directly so launch and resume need no alias translation. Built-in profiles define defaults for `claude` (`claude-fable-5-2`, `Opus`, `Sonnet`, `Haiku`), `codex` (`gpt-6.3-astra`, `gpt-6.2-sol`, `gpt-6.1-terra`, `gpt-6-luna`), and `agy` (`gemini-4-carbon`, `gemini-4-neon`, `gemini-helium`, `gemini-4-hydrogen`), while `copilot` and custom profiles start unmapped. `Tutti:Agents:<name>:Tiers:<slug>` overrides or clears (when blank) any tier without modifying `ArgumentTemplate`. `AgentProfile.ResolveModel(ModelTier?)` returns the tier's mapped model when a tier is specified or falls back to `DefaultModel` when `null`.
  - **Claude Code** runs `claude -p {prompt} --model {model} --dangerously-skip-permissions --output-format stream-json --verbose` with default model `sonnet`.
  - **Codex CLI** runs [non-interactively](https://developers.openai.com/codex/noninteractive/) as `codex exec --yolo --skip-git-repo-check [--model={model}] -- {prompt}`. The worker sets the working directory. The Git check is skipped because a job without a repository gets an empty directory. The separator keeps the prompt positional. The built-in template omits the model option when the owner leaves it blank so Codex uses its local default.
  - **[Antigravity](https://antigravity.google/docs/cli/headless/)** uses `agy --dangerously-skip-permissions --mode auto [--model={model}] --print {prompt}`.
  - **[GitHub Copilot](https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-programmatic-reference)** uses `copilot --yolo --no-ask-user --silent [--model={model}] --prompt {prompt}`.
  - `Tutti:Agents:<name>` overrides `Path`, `Arguments`, `DefaultModel` and `TimeoutSeconds` (`<= 0` leaves it off; positive values clamp to 60-14,400) or adds another profile. Built-in templates with optional model omit `--model={model}` when blank; custom templates are passed verbatim and never rewritten.
- **`AgentRegistry`** treats exit 127 from the VS Code `copilot-shim` launcher as a missing CLI. Other probe failures retain their diagnostics.
- **`JobWorker.ProfileFor`** selects the installed agent named in the job capabilities or the first installed profile in node priority order. Codex leads by default, followed by the other profiles alphabetically with Antigravity and Copilot last. The worker applies the selected profile's settings and uses the existing output, cancellation and timeout handling.
- **`AgentResolver`** — finds the executable in this order: `Tutti:Agents:<name>:Path`, `TUTTI_AGENT_<NAME>_BIN`, well-known folders (`~/.local/bin`, `~/.<name>/local`, `%LOCALAPPDATA%\Programs\<name>` on Windows, `/opt/homebrew/bin` and `/usr/local/bin` elsewhere), then each `PATH` folder. It returns an absolute path or nothing. On Windows only `.exe` and `.com` files are used, because a `.cmd` or `.bat` wrapper would run through `cmd.exe`, which parses arguments.
- **`AgentRegistry`** — holds the profiles and the latest `AgentStatus` for each (`installed`, `path`, `version`, `reason`: `not-found`, `probe-timeout` or `probe-failed`, `checkedAt`). `Capabilities` lists `agent:<name>` for installed profiles only, so scheduling (slice 049) never claims a job for a missing agent. `AgentProbeService` probes at start-up and every 10 minutes on the injected clock; `POST /api/node/agents/probe` probes now (the Settings page's **Check again**).
- **`AgentArguments.Build`** — substitutes placeholders into each template entry as literal text (the prompt last, so text inside it is never re-substituted) and returns a list. `ProcessRunner` passes it through `ProcessStartInfo.ArgumentList`, so no shell parses it.
- **`IProcessRunner` / `ProcessRunner`** (`backend/src/Tutti.Node/Adapters/ProcessRunner.cs`) — starts a process with an argument list, streams stdout and stderr lines, and on timeout or cancellation sends SIGTERM (Unix), waits 5 s, then kills the process tree. `IProcessEnvironment` reads environment variables. Tests use `FakeProcessRunner` and `FakeEnvironment`; real-process checks are in the opt-in `Tutti.Integration` project.
- **`GET /api/node`** — now includes `agents`, the probe result of each profile.

### Switch the local default (L2-028 AC17)

Run `node scripts/switch-provider.mjs [provider]` on the host. The command defaults to Codex. It uses the local owner session on port 7700 and keeps cookies in memory. The node saves priority and labels together. LocalAnnouncement includes NodeCapabilities.All on the next heartbeat. The label records preference even during a usage limit. Only the live agent capability indicates availability. Use the command for subsequent changes because manual priority edits leave the label unchanged.

```mermaid
sequenceDiagram
    participant CLI as switch-provider
    participant Node as Local Tutti
    participant Peers
    CLI->>Node: Get session and probe profiles
    CLI->>Node: Read settings and check availability
    opt Order or default-provider label changed
        CLI->>Node: PUT settings with priority and labels only
    end
    CLI->>Node: Read back priority and node capabilities
    Node-->>Peers: Announce capability list on heartbeat
```

### Git publication

An owner who starts a workflow with `@github-checkpoints` authorizes publication on the computers accepting the work. The planner requires `git:publish` and `tool:git`. Generated jobs inherit both requirements. An owner can also request `git:publish` on a repository job. A client token, prompt text alone or dependency output cannot enable full access.

The worker checks the Git identity, fetches origin and dry-runs a push of the remote tracking branch to its matching branch. Using the fetched revision keeps a concurrent update from turning a clean access check into a stale push. The agent receives the same remote-tracking refspec with a placeholder for the authorized branch. On a non-fast-forward race it fetches and repeats the check. A clean checkout behind the target can fast-forward before editing. Dirty or divergent work requires reconciliation without discarding local changes. The check never writes a remote ref. The worker reports the failed operation without copying credential helper output. When the workflow prepares its own repository, the agent checks access there before implementation.

For [L2-030 AC8 and L2-031 AC7](../../../specs/L2.md#l2-030-run-the-agent), `JobWorkspaces` recognizes Git and Git Credential Manager diagnostics for disabled credential prompts on failed commands. It checks all diagnostic lines because a later line may hide the cause. Checkout, fetch, dry run and branch push report the operation with fixed sign-in guidance. A permission error alone retains the existing access failure. Each retry runs Git in the worker's own session so the helper can use newly saved credentials.

Every built-in profile (`claude`, `codex`, `agy` and `copilot`) always launches with unrestricted permissions (`--dangerously-skip-permissions` for `claude` and `agy`; `--yolo` for `codex` and `copilot`) and never passes `--sandbox`, so all four built-in profiles advertise `git:publish` whenever `git` is on `PATH` and need no per-job permission flag rewriting. Custom argument templates remain verbatim and never advertise `git:publish`. Only owner-authorized jobs may request `git:publish`: client jobs, verification and unrelated work are still rejected from Git publication and do not receive publication environment settings, preflight checks or commit verification. Only use trusted workflows, factory members and repositories. Keep argument handling, standard input, login checks and timeouts intact. For publication jobs, set `TUTTI_NO_DEPLOY=1` and `GIT_TERMINAL_PROMPT=0`. After the ownership checks, use one job-specific Git policy for checkout, access checks, the agent and any branch push. On Windows omit the `GCM_INTERACTIVE` override so Git Credential Manager uses the account’s configuration, including an inherited `never`. Other platforms and ordinary worker Git commands still force `never`. Keep the shared worker environment unchanged. Report publication checkout and push failures by operation without logging helper output.

```mermaid
flowchart LR
    A{Authorized publication?} -->|No| B[Existing ordinary job policy or rejection]
    A -->|Yes| C{Windows?}
    C -->|Yes| D[Inherit helper preferences]
    C -->|No| E[Disable helper interaction]
    D --> F[Disable terminal prompts]
    E --> F
    F --> G[Checkout and preflight if supplied]
    G -->|Success| H[Agent and optional branch push]
    G -->|Failure| I[Stop with safe error]
```

The agent checks its own Git access and verifies actual pushes against the remote. Repository rules still govern testing and the destination.

### Large Codex jobs

The built-in Codex profile can send a complete prompt through standard input. Its worker advertises `input:codex-stdin` when the normal executable and readiness checks pass. A custom argument list keeps its existing transport. Saved model or timeout overrides alone do not change it.

Count UTF-8 bytes plus an extra byte for each double quote and backslash in the prepared prompt. This conservative size accounts for escaping on Windows and multi-byte text on other systems. The 24 KiB argument budget leaves room for the executable, options, model and workspace. Small prompts remain a single argument. For a larger input, Codex receives `-- -` after its usual options, the runner streams the exact UTF-8 bytes without a byte order mark or an extra newline and closes the pipe. The prompt requires no extra file.

The process runner reads both output streams concurrently with the input write. A deadline or cancellation stops the entire process tree even when a child never reads standard input. A closed input pipe cannot turn incomplete delivery into a successful job. Ordinary child processes still receive EOF immediately.

### Long instructions for other agents

Only the built-in Codex profile is known to take a whole prompt through standard input. For every other agent, `JobWorker` writes instructions over the same 24 KiB budget to `tutti-prompt-<id>.md` in the temporary folder ([L2-357](../../../specs/L2.md#l2-357-start-an-agent-with-long-instructions)). `{prompt}` then becomes a short text that names the file.

- It applies to the agent's own run, to a run that resumes a session and to the evaluator, whose instructions hold the result of up to 256 KiB.
- The file is outside the checkout, so it can't be committed and doesn't count as a change in a review-only job. On Linux and macOS its mode is `0600`.
- It is deleted with the run's other temporary files. A crash of the node can leave it behind for the system to clear.
- The budget is the same on every system. macOS and Linux allow more, but a job can move between computers.

### Usage limits and sign-in

A limited agent used to fail every job it was given and cancel all that depended on them ([L2-271](../../../specs/L2.md#l2-271-usage-limits-and-sign-in)).

- `UsageLimit.Read` looks at the last 10 output lines of a run that failed, or that ended without an answer. Agents print their own prose there too, so only complete known phrases count.
- `AgentRegistry.UsageLimitReached` suspends the profile. A suspended profile is not `Installed`, so capabilities, claims, publication and health follow without a second rule. An installation check alone cannot lift a usage limit early.
- Several runs can report one limit at once. Only the first one moves the growing wait on.
- A job that was claimed just before the suspension finds no profile when it starts. It goes back to the queue too.
- Peers get `tutti:suspended:<name>:<reason>:<Unix seconds>` in the announcement, after the version entry, where older versions don't look. Every computer can then say why a job waits.
- The registry atomically replaces `agent-limits.json` in local application data under its state lock. Each entry holds a profile name, UTC deadline and bounded backoff step. Before publishing the first probe, restore configured entries and arm remaining timers. Ignore invalid state and log storage failures. Sign-in stays independent. Successful runs clear backoff unless a concurrent limit is still active.
- The serialized probe reads quota for newly detected and blocked built-ins. On first detection a spent shared window starts a wait before advertising the profile. Use a reported Claude reset plus the safety margin when available. Claude Code reports session and weekly use through the zero-turn `/usage` command. Antigravity reports remaining fractions via `usage --json`. Require complete positive evidence for early recovery. A fully spent shared Claude window or exhaustion in every agy group keeps the profile suspended. Recheck at expiry and apply the next wait if still exhausted. A missing, failed or ambiguous report leaves timed recovery in charge. Custom templates keep their existing behavior.
- Bound command duration and frequency. Discard reports after classification. Check the suspension again under the state lock before applying a result so a newer failure wins.
- `GET /api/workflows/{id}/notices` groups a run's waiting jobs by agent for its page.

| Agent | Wording recognised | Seen in |
| --- | --- | --- |
| Claude Code | "hit your … limit · resets 7pm (Zone)", "… resets Jan 30, 11:30am (Zone)", "usage limit reached" | [Claude Help Center](https://support.claude.com/en/articles/12466728) |
| Codex | "hit your usage limit … try again at / in / later" | [OpenAI community](https://community.openai.com/t/1379645), [Inventive HQ](https://inventivehq.com/blog/codex-cli-usage-rate-limits), [zag-agent](https://docs.rs/zag-agent) |
| Copilot | "exceeded your premium request allowance", "reached your monthly limit", "request was rate-limited" | [GitHub Docs](https://docs.github.com/en/copilot/concepts/usage-limits), [GitHub community](https://github.com/orgs/community/discussions/192485) |
| Antigravity | "RESOURCE_EXHAUSTED … quota reached. Resets in 53h16m34s", "Resource has been exhausted" | [Google AI forum](https://discuss.ai.google.dev/t/203154) |

These are public reports, not captured from the owner's accounts. A new wording needs a pattern in `UsageLimit.cs` and a case in `UsageLimitTests`.

![An agent reaches its usage limit](diagrams/sequence-usage-limit.png)

### Sign-in expiry warnings (L2-337)

- During `AgentRegistry.ProbeAsync`, when probing the built-in `claude` profile (`ArgumentTemplate == AgentProfile.Claude.ArgumentTemplate`), run `claude auth status` with `ProbeTimeout` (8 s).
- Parse stdout JSON strictly for `loggedIn` (boolean) and `loginExpiresAt` (ISO-8601 `DateTimeOffset`). If `loggedIn` is `false`, classify the agent as `signed-out`. If `loginExpiresAt` parses, record `AgentStatus.SignInExpiresAt`. All other fields (email, organization, account identifiers, tokens) are discarded immediately and never logged or stored.
- If a command does not report a sign-in expiry (such as `codex`, `agy`, `copilot`, or a custom profile), or if the status command fails, times out, or returns unparseable output, leave `SignInExpiresAt` null and say nothing about expiry.
- `AgentRegistry.SignInExpiries` emits `tutti:signin-exp:<name>:<unixSeconds>` alongside `Suspensions` in `LocalAnnouncement.Build()`. Older peers ignore extra `tutti:` entries.
- Settings shows the expiry for this computer and for online peers that advertise `tutti:signin-exp:` or `tutti:suspended:<name>:signed-out:*`.
- When starting a workflow run in the editor, eligible computers (local and online peers matching `localOnly`, `requiredAgent`, and `modelTier`) are checked. If any matching agent is signed out or ends within 24 hours, the editor shows a non-blocking warning naming the computer(s) and agent(s) with **Start anyway**.
- During a run, `WorkflowEvents` emits a `sign-in` event whenever a job in the run (or its sub-runs) is waiting on `agent-signed-out`, was requeued with `FailureCauses.SignIn`, or failed with `FailureCauses.SignIn`, so the owner can receive an email alert.

![Warn before an agent's sign-in expires](diagrams/sequence-sign-in-expiry.png)

### What agents report

Agents used to print only text, so nothing could tell a busy agent from a hung one ([L2-272](../../../specs/L2.md#l2-272-what-the-agent-reports-while-it-works)).

- `AgentEvents.For` returns a reader only for the built-in Claude and Codex templates. Every other profile keeps plain text.
- The fields follow the published types of [`@anthropic-ai/claude-agent-sdk`](https://www.npmjs.com/package/@anthropic-ai/claude-agent-sdk) 0.3.358 (Claude Code 2.1.358) and [`@openai/codex-sdk`](https://www.npmjs.com/package/@openai/codex-sdk) 0.180.0. The CLIs weren't run with an account here.
- Claude's tokens come from `modelUsage`, because `usage` leaves subagents out. Until the result arrives they are summed per message, and the cost is unavailable. `total_cost_usd` is the CLI's own estimate.
- Codex counts cached tokens as part of `input_tokens`. Claude lists them apart, so they are added.
- `AgentLine.Said` is false for tool activity. Such lines reach the output, but not the failure summary or the usage-limit check, so a test that prints "usage limit reached" suspends nobody.
- `tool_progress` and `keep_alive` don't count as activity: a tool that hangs still sends them.
- A rejected `rate_limit_event` gives the reset time when the message has none (L2-271).
- `AgentRun` travels on `JobHeartbeat`, `JobCompleted` and `JobRequeued`. Peers from before it ignore it. A session ID must match `[A-Za-z0-9_-]{1,100}`, because it is later passed back to the CLI.

![An agent reports its run](diagrams/sequence-agent-events.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-028`](../../../../docs/specs/L2.md#l2-028-agent-profiles-and-cli-resolution) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | A node has one or more agent profiles. The built-in profiles are Claude Code, Codex CLI, Google Antigravity and GitHub Copilot. A job can require `agent:claude`, `agent:codex`, `agent:agy` or `agent:copilot`. Without an agent requirement, Codex leads by default, then other profiles in name order, followed by `agy` then `copilot`. Each has a name, an executable, an argument template using `{prompt}`, `{model}` and `{workspace}` placeholders, a default model and an optional timeout (off by default, L2-263). The executable is looked up in this order: `Tutti:Agents:<name>:Path`, the environment variable `TUTTI_AGENT_<NAME>_BIN`, the well-known install locations for the operating system, then `PATH`. At start-up and every 10 minutes, the node runs `<executable> --version` with an 8 s timeout and records whether it is installed, the path it resolved and the version. |
| [`L2-263`](../../../../docs/specs/L2.md#l2-263-configurable-agent-run-timeout) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | Agent run timeouts are off by default (`null`) and configurable per agent (60-14,400 s) in Settings or startup configuration. |
| [L2-271](../../../specs/L2.md#l2-271-usage-limits-and-sign-in) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | A limited or signed-out agent is suspended and its job goes back to the queue. |
| [L2-272](../../../specs/L2.md#l2-272-what-the-agent-reports-while-it-works) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Claude and Codex report session, activity, turns and usage; others are unavailable. |
| [L2-311](../../../specs/L2.md#l2-311-model-tiers-and-provider-defaults) | [L1-008](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | Define four ordered model tiers (`frontier`, `deep-work`, `balanced`, `fast`) with built-in provider defaults and configurable overrides per AI provider. |
| [L2-337](../../../specs/L2.md#l2-337-warn-before-an-agents-sign-in-expires) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Surface reported agent sign-in expiry per computer in Settings, warn (non-blocking) before starting a run, and emit a `sign-in` workflow event on mid-run sign-out. |

## Diagrams

### System context

The node starts agent CLIs installed on the same computer, as the signed-in user.

![System context — Agent profiles and CLI probe](diagrams/c4-context.png)

### Containers

Probe results are kept in memory and served by the local API.

![Containers — Agent profiles and CLI probe](diagrams/c4-container.png)

### Components

The registry resolves each profile and probes it through the process seam.

![Components — Agent profiles and CLI probe](diagrams/c4-component.png)

### Class structure

Profiles are immutable; statuses are replaced as a whole after each probe.

![Class structure — Agent profiles and CLI probe](diagrams/class.png)

### Probe an agent

A missing executable is never started; a slow one is stopped after 8 s (L2-028 AC2, AC3).

![Probe an agent — Agent profiles and CLI probe](diagrams/sequence-probe.png)

### Rank agents on this computer

[L2-040 AC5](../../../specs/L2.md#l2-040-settings-drawer) and L2-028 AC10–11. GET /api/node/settings returns agents in priority order and their names as `agentPriority`. The drawer tracks rows by name so drag and arrow moves keep edits together. Only Save sends the complete ordered names alongside the overrides. Reject any list that is not a permutation of configured names before writing. Keep the order on partial updates.

Store the names separately from sparse model and timeout overrides in the existing SQLite settings JSON. On load ignore removed names and append new ones in default order. Older records have no priority and use the default. Probe status affects eligibility only. Running jobs keep their selected process.

![Save priority and select an agent](diagrams/sequence-priority.png)

### Run a Codex job

A successful probe enables scheduling. The worker selects the prompt transport after preparing all instructions.

![Run a Codex job](diagrams/sequence-codex.png)

### Run an Antigravity or Copilot job

Both profiles use the worker's workspace and stream their output through the existing runner.

![Antigravity and Copilot job execution](diagrams/sequence-agy-copilot.png)

### Verification before success

Issue 248 covers L2-030 AC9 and L2-113 AC7. The worker captures the checkout revision and branch before starting an implementation. After output validation and any requested job branch push, it checks the new HEAD against the original base. Fetch from the supplied URL even if the agent rewrote origin. The fetched tip may have advanced. Check ancestry with Git and keep raw helper output out of job results.

```mermaid
flowchart TD
    A[Valid output from implementation with publication access] --> B{Owner supplied checkout?}
    B -->|Yes| C[Require a new descendant of the base]
    B -->|No| D[Require pushed GitHub checkpoints]
    C --> E[Fetch selected branch and verify HEAD]
    E --> F{Workflow evidence?}
    F -->|Yes| D
    F -->|No| G[Record branch and commit]
    D --> H[Check branch names and verify each receipt against GitHub]
    H --> G
```

In workflows without a checkout, use a temporary bare repository for verification and only the GitHub URLs allowed by the checkpoint schema. A receipt cannot select a different target for the owner's checkout. Fail closed on Git errors, absent proof or an unchanged implementation. Reviews and ordinary jobs retain their previous behavior. Exercise zero-exit failures and remote advancement through the worker with scripted Git responses.

## Guided setup

[L2-352](../../../specs/L2.md#l2-352-guided-agent-setup) · [Issue 525](../../../issues/525-agent-setup.md)

Settings shows one guide per allowed profile on the named worker. The owner can leave the drawer at any time. Installation and account setup happen outside Tutti. Expanding a guide or checking status never saves settings, grants consent or submits a job.

The registry projects the existing results for GET /api/node, POST /api/node/agents/probe and factory diagnostics. The legacy installed flag continues to control scheduling. The additive executableFound flag describes discovery, setupProvider identifies a built-in template with vendor instructions, and readiness carries the failure reason or ready/unknown. A successful Codex status or explicit Claude loggedIn true with successful exit and no elapsed expiry verifies readiness. Unknown, malformed or missing evidence never implies a working account. Suspensions take precedence. Keep custom templates generic even if they reuse a built-in name. No authentication output leaves the worker.

Use the existing serialized probe and node event refresh. The Angular store prevents duplicate manual requests and marks prior results on request failure. Display status separately from advanced fields. Native disclosures preserve drafts, and invalid fields expand before receiving focus. An older node without evidence gets conservative guidance.

![Recheck local agents](diagrams/sequence-agent-setup.png)

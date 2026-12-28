# The tutti command

## Overview

`tutti` sends jobs to Tutti from a terminal or a script, as a client program with its own token (L2-059). It has `submit` and `jobs` (119), `wait` (120), `cancel` (121), `--cacert` (122) and `follow` (123). It is a .NET console app, published self-contained beside the node, so the computer needs no .NET. The installers put it on the user's `PATH`.

- **client token** — read only from `TUTTI_TOKEN`, never from an argument, so it stays out of shell history and process lists
- **address** — `--url`, else `TUTTI_URL`, else `https://tutti.local`; from another device, `https://<name>.local:7443` (L2-075)
- **lost answer** — the request reached Tutti, but the connection ended before its answer came back

## Description

- **[Create Tutti jobs](../../../../.agents/skills/create-tutti-jobs/SKILL.md)** (L2-079 AC10–11). The project provides the same skill under `.claude/skills` and `.agents/skills`. It prefers a [native workflow](../../workflows/run-workflow/README.md) for multiple jobs. When that option is unavailable, `scripts/workflow.py` validates a JSON plan and previews it by default.
  - With `--submit`, the helper sends every ready job through `tutti submit` and uses `tutti wait` for prerequisites. A failed prerequisite blocks its dependents. Only `inputs` forwards text. A `needs` edge only orders execution.
  - A receipt beside the plan stores its digest, a run identifier and the confirmed job IDs. On resume the helper rejects a changed plan, skips confirmed submissions and reuses the same key for an unanswered submission.

- **Program** (`backend/src/Tutti.Cli`, assembly `tutti`, no packages)
  - `TuttiCli.RunAsync(args, CliContext)` reads the command word and hands the rest to `SubmitCommand` or `JobsCommand`. `--help` and `--version` need no token. `--url` may come before or after the command.
  - `CliContext` holds what a run touches: environment variables, standard input, output and error, the working folder, and the HTTP handler. `Program.cs` passes the real ones; the acceptance tests pass their own and run the command in-process.
  - `Arguments` parses `--name value` and `--name=value`. An unknown option is wrong usage. `--token` is refused by name: "tutti reads the token only from TUTTI_TOKEN, never from an argument, …", without echoing the value.
  - Every failure is a `CliFailure`: its message goes to standard error, and its exit code ends the run.

    | Exit | When |
    | --- | --- |
    | 0 | done; the job `Succeeded` |
    | 1 | the job `Failed` |
    | 2 | wrong usage, or a bad schema file |
    | 3 | `TUTTI_TOKEN` missing, or the token refused (`401`, or `429` for too many failed sign-ins) |
    | 4 | Tutti refused the request: its title, detail and each field error |
    | 5 | Tutti can't be reached, answers `5xx`, or its certificate is not trusted |
    | 6 | the job was `Cancelled` |
    | 7 | `--timeout` reached; the job goes on |
    | 130 | Ctrl+C; the job goes on |

- **`tutti submit <prompt>`** (`Commands/SubmitCommand.cs`)
  - The prompt is the words given, or standard input with `-`. The prompt's first non-empty line, cut at 200 characters, is the default; `--title` overrides it.
  - `--format` and `--schema` become `output`. A schema file is read from the working folder and parsed before anything is sent; JSON errors name the file, line and column. A schema without `--format` means `json`.
  - `--time-limit` takes seconds or a duration (`90s`, `10m`, `2h`, `1h30m`) and sends `timeLimitSeconds`. The node checks the range (L2-064).
  - `--tier frontier|deep-work|balanced|fast` sends `modelTier` (L2-312 AC4); any other value is wrong usage (exit 2).
  - `--repo <url>[@ref]`: the ref follows the last `@` in the URL's path, so the `git@` of `git@github.com:studio/app.git@release/1.2` stays part of the URL.
  - `--callback <url>` sends `callback.url`, with `callback.secret` from `TUTTI_CALLBACK_SECRET`; without the variable it is wrong usage.
  - It sends `Idempotency-Key`, from `--key` or a random `tutti-<32 hex>`. It prints only the job ID on standard output, and any `waiting.message` (L2-069) on standard error.
- **`tutti jobs [--status <status>]`** (`Commands/JobsCommand.cs`)
  - It pages through `GET /api/jobs?limit=200` by `nextCursor`. A token sees only its own jobs (L2-062), newest first.
  - It prints a header and one row per job: the full ID, status, the time it was sent in local time (`yyyy-MM-dd HH:mm`) and the title.
  - With no jobs it prints nothing and says "No jobs." on standard error. An unknown status is the node's `400`, exit 4.
- **`tutti wait <job ID>`** and **`tutti submit --wait`** (`Commands/WaitCommand.cs`)
  - It reads `GET /api/jobs/{id}` until the job ends: after 1 s, then 1 s longer each time, up to 5 s apart.
  - Each change goes to standard error: "Queued", the `waiting` message (L2-069), "Running on <computer>", "Blocked until the jobs it depends on finish" and "Succeeded". `--quiet` leaves them out.
  - The job's answer now carries `nodeName`, the name of the computer that holds it (`ComputerNames`: this computer's settings, or the peer table). Like `waiting`, it is worked out as the answer is read and never stored. A client token can't read the peers.
  - **Output.** `result.output` goes to standard output: text as it is, and JSON (when the draft's `output.format` is `json`) on one compact line, or indented with `--pretty`. A line break is added if the output has none.
  - **Failed** prints "The job failed: <summary>" and each `outputErrors` item as `<path>: <message>`, and still prints the output (L2-066).
  - **Cancelled** prints "The job was cancelled by <client>", or "by the owner, in the Tutti app" when `cancelledBy` is empty.
  - **Lost touch.** When Tutti can't be reached, it says "Lost touch with Tutti. Trying again…" once, and keeps trying every 5 s until it answers or the timeout ends.
  - **Stopping.**
    - `--timeout <duration>` stops with "Stopped waiting after <duration>. The job is still running; tutti wait <id> waits again." and exit 7.
    - Ctrl+C (`CliContext.Cancel`, set by `Console.CancelKeyPress`) stops with "Stopped waiting. The job keeps running; cancel it with: tutti cancel <id>" and exit 130.
    - Neither cancels the job.
  - Another client's job, or a missing one, is "No job <id> for this token", exit 4.
  - With `--wait`, `submit` prints "Job <id>" on standard error, so standard output carries only the output.
- **`tutti follow <job ID>`** and **`tutti submit --follow`** (`Commands/FollowCommand.cs`, L2-083)
  - It does what `wait` does, with the same options, and also prints the agent's lines on standard error as the agent prints them. An `OutputFollower` reads them from `GET /api/jobs/{id}/output` with `Accept: text/event-stream`, the stream the job's page uses (L2-038), while `WaitAsync` reads the status. Both write to one synchronised standard error.
  - That route is now a client route for the client's own jobs (`ClientRoutes`, `OutputEndpoint`): another job is `404`, and the UI session reads it as before. A job running on a peer is relayed by the computer that holds the token, as for the UI.
  - **No line lost or printed twice.** Each connection starts with a `snapshot` of every line so far, then `output` batches, then `end`. The follower counts the lines of each connection and prints only those past the count already printed. It connects again after a drop, after `end` while the job has not ended (a queued job's stream ends at once), and after 60 s without even a keep-alive.
  - When the job ends, `WaitAsync` asks the follower to finish: one last pass prints the lines it has not printed, within 10 s, before the output.
  - Ctrl+C prints "Stopped following. The job keeps running; cancel it with: tutti cancel <job ID>" and exits 130. `submit` takes `--wait` or `--follow`, not both.
- **`tutti cancel <job ID> [--wait]`** (`Commands/CancelCommand.cs`)
  - It sends `POST /api/jobs/{id}/cancel` (L2-067) and prints "Cancelling <job ID>".
  - With `--wait` it reads the job, as `wait` does, until it is `Cancelled` (exit 0). A job that finishes another way first is "The job finished as <status> before it could be cancelled", exit 4.
  - The node's `409` becomes "The job has already finished" and its `404` "No job <job ID> for this token", both exit 4: `CliFailure.Status` carries the answer's status.
- **Certificates** (`Authorities.cs`, L2-082)
  - Every command takes `--cacert <file>`, before or after its name; `TUTTI_CA_CERT` names the file when the option is not given. The file is read from the working folder, PEM or DER: a missing file is "Can't read <file>: there is no such file." and one that holds no certificate "<file> is not a certificate in PEM or DER.", both exit 2.
  - With an authority, the client checks the certificate as the system does first. Only when the chain is the sole problem does it build the chain again, trusting that authority as well. A wrong host name is never accepted, and nothing turns the check off: `--insecure` and the like are unknown options.
- **Calls** (`TuttiApi.cs`)
  - One `HttpClient`, 30 s timeout, `Authorization: Bearer`, `User-Agent: tutti/<version>`.
  - A lost answer is sent again: a connection error, an ended stream, a timeout, or a `502`/`503`/`504` from the gateway. Each command makes at most 3 attempts, 1 s then 2 s apart, with the same body and headers. So the same `Idempotency-Key` returns the job the first attempt made (L2-068), and exactly one job exists.
  - A TLS failure is not retried. It says "The certificate of <host> is not trusted. Pass --cacert <file> with Tutti's certificate authority, which you can download in Tutti, under Clients & network, then Network." (L2-077, L2-082)
- **Installers**
  - **macOS and Linux** (`installer/tutti-command.sh`):
    - `link_tutti_command` links `~/.local/bin/tutti` to the published `tutti`. It adds one marked line to the login profile (`~/.zprofile` on macOS, `~/.profile` on Linux), and to `~/.bash_profile` and `~/.zprofile` if they exist. The line puts `~/.local/bin` on `PATH` only when it is missing, so re-installing adds nothing.
    - `unlink_tutti_command` removes the link, only if it points into Tutti's folder, and the marked lines.
    - `install.sh` publishes `Tutti.Cli` into the node's folder, and `uninstall.sh` (or `install.sh --uninstall` on Linux) calls `unlink_tutti_command`.
  - **Windows** (`lib.ps1`): `install.ps1` publishes `Tutti.Cli` into the app folder, and `Add-TuttiCommandPath` adds that folder to the user's `Path` once. Windows tells open programs, so new terminals find `tutti`. `-Uninstall` takes it out again with `Remove-TuttiCommandPath`.
  - The program shares the node's self-contained runtime files, so it adds about 0.2 MB beside them.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-080`](../../../specs/L2.md#l2-080-tutti-wait) | [`L1-024`](../../../specs/L1.md#l1-024-the-tutti-command) | `tutti wait` and `tutti submit --wait`: the output on standard output, status changes on standard error, retrying after a dropped connection, and exit codes 0, 1, 6, 7 and 130. |
| [`L2-081`](../../../specs/L2.md#l2-081-tutti-cancel) | [`L1-024`](../../../specs/L1.md#l1-024-the-tutti-command) | `tutti cancel`, with `--wait`, and its two refusals. |
| [`L2-083`](../../../specs/L2.md#l2-083-tutti-follow) | [`L1-024`](../../../specs/L1.md#l1-024-the-tutti-command) | `tutti follow` and `submit --follow`: the agent's lines as they come, each once across dropped connections, on the job's output stream, now a client route. |
| [`L2-082`](../../../specs/L2.md#l2-082-tutti-certificate-option) | [`L1-024`](../../../specs/L1.md#l1-024-the-tutti-command) | `--cacert` and `TUTTI_CA_CERT`: Tutti's authority trusted as well as the system's, with the host name always checked. |
| [`L2-079`](../../../specs/L2.md#l2-079-tutti-submit-and-tutti-jobs) | [`L1-024`](../../../specs/L1.md#l1-024-the-tutti-command) | `tutti submit` and `tutti jobs`, with the token from `TUTTI_TOKEN` only, the address from `--url`, `TUTTI_URL` or `https://tutti.local`, the options of a draft, a random idempotency key sent again after a lost answer, the exit codes, and `tutti` on the user's `PATH` after installing. |

## Diagrams

### System context

![System context — The tutti command](diagrams/c4-context.png)

### Class structure

![Class structure — The tutti command](diagrams/class.png)

### Submit, with a lost answer

![Submit, with a lost answer — The tutti command](diagrams/sequence.png)

### Wait for a job

![Wait for a job — The tutti command](diagrams/sequence-wait.png)

### Coordinate related jobs from a local plan

The helper submits two reviews together. The brief requires successful text results from both.

![Preview and submit the release review plan](diagrams/sequence-skill.png)

### Follow a job, across a dropped connection

![Follow a job, across a dropped connection — The tutti command](diagrams/sequence-follow.png)

## Notes

- A .NET console app, not a Node.js script: it ships with the node's runtime, so installing Tutti is enough. The node already publishes self-contained for each platform.
- `CliContext` is the seam for the outside world (ADR 0001). The command starts no processes (ADR 0002).
- The tests run the command in-process against a node on a real port (`TestNode.OnRealPort`). `DroppingProxy` loses the first answer after the node has made the job. It rewrites `Host` as the gateway does. One test also starts the built `tutti.dll` to check `--version` against `VERSION`.
- The installer tests run the installers with stubbed tools. A new terminal is a clean login environment that reads the profile, then runs `tutti --version`.

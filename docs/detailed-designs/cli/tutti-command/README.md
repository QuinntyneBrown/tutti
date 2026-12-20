# The tutti command: submit and jobs

## Overview

`tutti` sends jobs to Tutti from a terminal or a script, as a client program with its own token (L2-059). This slice gives it `submit` and `jobs`; `wait`, `cancel`, `--cacert` and `follow` come in 120 to 123. It is a .NET console app, published self-contained beside the node, so the computer needs no .NET. The installers put it on the user's `PATH`.

- **client token** — read only from `TUTTI_TOKEN`, never from an argument, so it stays out of shell history and process lists
- **address** — `--url`, else `TUTTI_URL`, else `https://tutti.local`; from another device, `https://<name>.local:7443` (L2-075)
- **lost answer** — the request reached Tutti, but the connection ended before its answer came back

## Description

- **Program** (`backend/src/Tutti.Cli`, assembly `tutti`, no packages)
  - `TuttiCli.RunAsync(args, CliContext)` reads the command word and hands the rest to `SubmitCommand` or `JobsCommand`. `--help` and `--version` need no token. `--url` may come before or after the command.
  - `CliContext` holds what a run touches: environment variables, standard input, output and error, the working folder, and the HTTP handler. `Program.cs` passes the real ones; the acceptance tests pass their own and run the command in-process.
  - `Arguments` parses `--name value` and `--name=value`. An unknown option is wrong usage. `--token` is refused by name: "tutti reads the token only from TUTTI_TOKEN, never from an argument, …", without echoing the value.
  - Every failure is a `CliFailure`: its message goes to standard error, and its exit code ends the run.

    | Exit | When |
    | --- | --- |
    | 0 | done |
    | 2 | wrong usage, or a bad schema file |
    | 3 | `TUTTI_TOKEN` missing, or the token refused (`401`, or `429` for too many failed sign-ins) |
    | 4 | Tutti refused the request: its title, detail and each field error |
    | 5 | Tutti can't be reached, answers `5xx`, or its certificate is not trusted |

- **`tutti submit <prompt>`** (`Commands/SubmitCommand.cs`)
  - The prompt is the words given, or standard input with `-`. Kind `custom` and the prompt's first non-empty line, cut at 200 characters, are the defaults; `--kind` and `--title` override them.
  - `--format` and `--schema` become `output`. A schema file is read from the working folder and parsed before anything is sent; JSON errors name the file, line and column. A schema without `--format` means `json`.
  - `--time-limit` takes seconds or a duration (`90s`, `10m`, `2h`, `1h30m`) and sends `timeLimitSeconds`. The node checks the range (L2-064).
  - `--repo <url>[@ref]`: the ref follows the last `@` in the URL's path, so the `git@` of `git@github.com:studio/app.git@release/1.2` stays part of the URL.
  - `--callback <url>` sends `callback.url`, with `callback.secret` from `TUTTI_CALLBACK_SECRET`; without the variable it is wrong usage.
  - It sends `Idempotency-Key`, from `--key` or a random `tutti-<32 hex>`. It prints only the job ID on standard output, and any `waiting.message` (L2-069) on standard error.
- **`tutti jobs [--status <status>]`** (`Commands/JobsCommand.cs`)
  - It pages through `GET /api/jobs?limit=200` by `nextCursor`. A token sees only its own jobs (L2-062), newest first.
  - It prints a header and one row per job: the full ID, status, the time it was sent in local time (`yyyy-MM-dd HH:mm`) and the title.
  - With no jobs it prints nothing and says "No jobs." on standard error. An unknown status is the node's `400`, exit 4.
- **Calls** (`TuttiApi.cs`)
  - One `HttpClient`, 30 s timeout, `Authorization: Bearer`, `User-Agent: tutti/<version>`.
  - A lost answer is sent again: a connection error, an ended stream, a timeout, or a `502`/`503`/`504` from the gateway. Each command makes at most 3 attempts, 1 s then 2 s apart, with the same body and headers. So the same `Idempotency-Key` returns the job the first attempt made (L2-068), and exactly one job exists.
  - A TLS failure is not retried. It says the certificate is not trusted and points to Settings > Network (L2-077).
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
| [`L2-079`](../../../specs/L2.md#l2-079-tutti-submit-and-tutti-jobs) | [`L1-024`](../../../specs/L1.md#l1-024-the-tutti-command) | `tutti submit` and `tutti jobs`, with the token from `TUTTI_TOKEN` only, the address from `--url`, `TUTTI_URL` or `https://tutti.local`, the options of a draft, a random idempotency key sent again after a lost answer, the exit codes, and `tutti` on the user's `PATH` after installing. |

## Diagrams

### System context

![System context — The tutti command](diagrams/c4-context.png)

### Class structure

![Class structure — The tutti command](diagrams/class.png)

### Submit, with a lost answer

![Submit, with a lost answer — The tutti command](diagrams/sequence.png)

## Notes

- A .NET console app, not a Node.js script: it ships with the node's runtime, so installing Tutti is enough. The node already publishes self-contained for each platform.
- `CliContext` is the seam for the outside world (ADR 0001). The command starts no processes (ADR 0002).
- The tests run the command in-process against a node on a real port (`TestNode.OnRealPort`). `DroppingProxy` loses the first answer after the node has made the job. It rewrites `Host` as the gateway does. One test also starts the built `tutti.dll` to check `--version` against `VERSION`.
- The installer tests run the installers with stubbed tools. A new terminal is a clean login environment that reads the profile, then runs `tutti --version`.

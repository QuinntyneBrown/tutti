# Redact credentials from output and logs

## Overview

Agents run with the user's own credentials, and they often print them: a token in a failing curl command, an environment dump, a stack trace. Job output and results travel to other computers in the factory, and logs are read by whoever diagnoses a problem. This feature masks credentials before output is stored, streamed or summarised, and in every log message, so they never leave the node that holds them.

- **known token format** — a credential recognisable by its shape: GitHub (`ghp_`, `gho_`, `github_pat_`…), Anthropic and OpenAI (`sk-ant-`, `sk-`), AWS access keys (`AKIA`, `ASIA`), Slack (`xox?-`), Google (`AIza`), GitLab (`glpat-`), JWTs, `Bearer` values and PEM private keys
- **secret environment value** — the value of an environment variable whose name contains TOKEN, KEY, SECRET or PASSWORD, at least 6 characters long
- **mask** — the text `[REDACTED]` that replaces a match

## Description

- **`Redactor`** (`backend/src/Tutti.Node/Security/Redactor.cs`) — `Redact(text)` first replaces every secret environment value (longest first, so one inside another is fully masked), then every known token format, with `[REDACTED]`. Values shorter than 6 characters are ignored, so ordinary words are never masked. `Refresh()` re-reads the environment; the worker calls it before each run.
- **Worker** — each output line is redacted before it is appended to the output log and to the result tail, so the stored log, the summary in `JobCompleted` and the stream added in slice 062 all carry the masked text. Every summary written to the ledger (including "Unexpected error: …") is redacted too.
- **`RedactingLoggerFactory`** — replaces the host's `ILoggerFactory`. Each logger redacts the formatted message, string values in the structured state, and the exception's text (passed on as a `RedactedException` that keeps the original type name) before any provider sees them, so the console, files and the structured JSON logs of slice 076 all receive masked text.
- **What is not redacted** — the user's own job draft (title, prompt) is user data and is kept as written.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-048`](../../../../docs/specs/L2.md#l2-048-secrets-and-credentials-stay-local) | [`L1-014`](../../../../docs/specs/L1.md#l1-014-security) | Agent credentials, git credentials, API keys and environment variables of a node are never put in a mesh message, a ledger event, a result or a log. Before output is stored or streamed, it is filtered by redaction rules (known token formats, plus values of environment variables whose names contain `TOKEN`, `KEY`, `SECRET` or `PASSWORD`), which replace matches with `[REDACTED]`. |

## Diagrams

### System context

Credentials stay on the node; peers and logs see only masked text.

![System context — Redact credentials from output and logs](diagrams/c4-context.png)

### Containers

Redaction sits between the agent and every place output is kept.

![Containers — Redact credentials from output and logs](diagrams/c4-container.png)

### Components

One `Redactor` serves the worker and the logger factory.

![Components — Redact credentials from output and logs](diagrams/c4-component.png)

### Class structure

The logger wrapper rebuilds the log state with masked values.

![Class structure — Redact credentials from output and logs](diagrams/class.png)

### Redact a line of agent output

The raw line is never stored; every copy is masked (L2-048 AC1).

![Redact a line of agent output — Redact credentials from output and logs](diagrams/sequence-output.png)

### Redact a log message

Providers only ever receive masked messages and exceptions (L2-048 AC2).

![Redact a log message — Redact credentials from output and logs](diagrams/sequence-log.png)

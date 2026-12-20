# Job output

## Overview

A client program wants the agent's answer, not its log. A job asks for `text` or `json` output; the agent writes its final answer to the file named by `TUTTI_OUTPUT_FILE`, and the computer that ran it puts the answer into the job's result. Every computer then returns it from `GET /api/jobs/{id}` as `result.output`, so a client reads it wherever it asks.

- **output format** — `text` (the default) or `json`, from the draft's `output.format`
- **output file** — `.tutti-output` in the workspace, named to the agent by `TUTTI_OUTPUT_FILE` and by the preamble
- **output** — the file's content after redaction: a string for `text`, a JSON value for `json`

## Description

- **Draft** — `JobDraft.Output` is a `JobOutputSpec { Format }` (`OutputFormat.Text` or `Json`), or none for text. `JobDraftParser` accepts `output: { format }`, refuses any other property inside it (`output.<name>`, "Unknown property.") and any other format (`output.format`, "Use text or json."). Issue 103 adds `output.schema`. The format does not take part in the dedup identity: the same prompt with another format is still the same work.
- **Environment** — `AgentRunRequest` gains `Environment`. `JobWorker` sets `TUTTI_OUTPUT_FILE` to `<workspace>/.tutti-output` and passes it through `AgentRunner` to `ProcessSpec.Environment`. When the workspace is a git checkout, `.tutti-output` is added to `.git/info/exclude`, so a pushed branch never carries it.
- **Preamble** — after the summary line it adds: "Write your final answer to the file named by the environment variable TUTTI_OUTPUT_FILE (<path>)." and, for `json`, "Write exactly one JSON value to it, and nothing else."
- **`JobOutputReader`** (`backend/src/Tutti.Node/Worker/JobOutputReader.cs`) — runs only after an exit with 0, before the branch is pushed. It reads the file as UTF-8 and returns the output or a failure:
  - larger than 256 KiB: "The output is larger than 256 KiB"
  - `text`, missing or empty: the result summary (the last 4000 characters of output)
  - `json`, missing or empty: "The agent wrote no output"
  - `json` that does not parse: "The output is not valid JSON: <reason>"
  - otherwise the content, redacted (L2-048) before it is parsed, as a JSON string or the parsed JSON value.
  A failure fails the job with that summary; the push is skipped.
- **Result** — `JobCompleted.Output` (a `JsonElement`, left out when there is none) carries the output; `JobState` copies it to `JobResult.Output`. A large `JobCompleted` already travels to peers as a `LedgerBatch` transfer, so the output reaches every computer with no new message, and `GET /api/jobs/{id}` returns it in `result.output`. A failed job keeps only its summary.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-065`](../../../specs/L2.md#l2-065-output-format-and-job-output) | [`L1-021`](../../../specs/L1.md) | A draft can carry `output: { format }`, `text` or `json`. The agent writes its answer to `TUTTI_OUTPUT_FILE`; after an exit with 0 the node reads it (UTF-8, at most 256 KiB), redacts it and, for `json`, parses it. Every computer returns it from `GET /api/jobs/{id}` as `result.output`. |
| [`L2-020`](../../../specs/L2.md#l2-020-submit-a-job) | [`L1-006`](../../../specs/L1.md#l1-006-job-submission-from-the-ui) | The draft gains `output.format`. |
| [`L2-030`](../../../specs/L2.md#l2-030-run-the-agent) | [`L1-008`](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | The preamble names the output file, and the result carries the output. |

## Diagrams

### System context

The client asks any computer; the answer travels with the job's result.

![System context — Job output](diagrams/c4-context.png)

### Components

The worker reads the file once, after the agent exits; the ledger carries the output.

![Components — Job output](diagrams/c4-component.png)

### Class structure

The output is a JSON value on the result, so text and JSON share one field.

![Class structure — Job output](diagrams/class.png)

### A job writes JSON output

A missing, oversized or broken file fails the job with a plain summary.

![A job writes JSON output — Job output](diagrams/sequence.png)

## Notes

- Schemas come with issue 103; showing `result.output` on the job's page is not designed yet.
- A peer that predates this slice ignores `output` on `JobCompleted` but refuses a draft that has `output` (L2-046), so such a job runs only on updated computers.

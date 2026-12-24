# Job output

## Overview

A client program wants the agent's answer, not its log. A job asks for `text` or `json` output; the agent writes its final answer to the file named by `TUTTI_OUTPUT_FILE`, and the computer that ran it puts the answer into the job's result. Every computer then returns it from `GET /api/jobs/{id}` as `result.output`, so a client reads it wherever it asks.

- **output format** — `text` (the default) or `json`, from the draft's `output.format`
- **output file** — `.tutti-output` in the workspace, named to the agent by `TUTTI_OUTPUT_FILE` and by the preamble
- **output** — the file's content after redaction: a string for `text`, a JSON value for `json`
- **schema** — a JSON Schema (draft 2020-12) a `json` job can ask its output to match (L2-066)
- **output errors** — up to 20 `{ path, message }` items saying, in plain words, where the output didn't match

## Description

For a standalone text job, the preamble requests a first line of TUTTI_FAILED followed by the reason when work cannot finish. JobOutputReader checks the redacted answer file before JobWorker can publish. Accept an explicit leading Blocked heading from older agents too. Keep the existing summary fallback for absent files. Never scan logs for keywords.

~~~mermaid
flowchart LR
    A[Redacted text file] --> B{Failure marker or blocked heading?}
    B -->|Yes| C[Bound reason and record Failed]
    B -->|No| D[Normal publication and completion]
~~~


- **Draft** — `JobDraft.Output` is a `JobOutputSpec { Format }` (`OutputFormat.Text` or `Json`), or none for text. `JobDraftParser` accepts `output: { format }`, refuses any other property inside it (`output.<name>`, "Unknown property.") and any other format (`output.format`, "Use text or json."). Issue 103 adds `output.schema`. The format does not take part in the dedup identity: the same prompt with another format is still the same work.
- **Environment** — `AgentRunRequest` gains `Environment`. `JobWorker` sets `TUTTI_OUTPUT_FILE` to `<workspace>/.tutti-output` and passes it through `AgentRunner` to `ProcessSpec.Environment`. When the workspace is a git checkout, `.tutti-output` is added to `.git/info/exclude`, so a pushed branch never carries it.
- **Preamble** — after the summary line it adds: "Write your final answer to the file named by the environment variable TUTTI_OUTPUT_FILE (<path>)." and, for `json`, "Write exactly one JSON value to it, and nothing else."
- **`JobOutputReader`** (`backend/src/Tutti.Node/Worker/JobOutputReader.cs`) — runs only after an exit with 0, before the branch is pushed. It reads the file as UTF-8 and returns the output or a failure:
  - larger than 256 KiB: "The output is larger than 256 KiB"
  - `text`, missing or empty: the result summary (the agent's last message, or without events the last 4000 characters of output)
  - `json`, missing or empty: "The agent wrote no output"
  - `json` that does not parse: "The output is not valid JSON: <reason>"
  - otherwise the content, redacted (L2-048) before it is parsed, as a JSON string or the parsed JSON value.
  A failure fails the job with that summary; the push is skipped.
- **Schemas (issue 103)** — `JobOutputSpec.Schema` holds the schema as a `JsonElement`. `OutputSchemas` (`backend/src/Tutti.Node/Jobs/OutputSchemas.cs`) wraps JsonSchema.Net 7.4.0 (MIT; draft 2020-12), so no other code knows the library:
  - **At submit** — `JobDraftParser` refuses a schema with `format: "text"` and one larger than 64 KiB (both keyed `output.schema`). It then walks the schema for `$ref` and `$dynamicRef`: any value that does not start with `#` is refused with the code `output-schema-external-ref`, before the library sees it, so nothing is ever fetched. Last, the schema is evaluated against the draft 2020-12 meta-schema; a failure is refused with `output-schema-invalid`. A peer runs the same checks on the drafts it receives (L2-046).
  - **Preamble** — a job with a schema adds "Your answer must match this JSON Schema:" and the schema itself.
  - **After the run** — when the output parsed, `OutputSchemas.Check` evaluates it with the hierarchical output, keeps the failing leaves, and turns each into `{ path, message }`: the instance location as a JSON Pointer, and a sentence written per keyword (`required`: "acceptance_criteria is missing; the schema requires it.", `enum`: "priority is \"urgent\"; the schema allows low, normal or high.", `type`: "total is a string; the schema wants an integer.", and so on, with a generic sentence for any other keyword). At most 20 are kept. Any error fails the job with "The output does not match the schema"; the output stays in the result.
- **Result** — `JobCompleted.Output` (a `JsonElement`, left out when there is none) carries the output and, after a mismatch, `OutputErrors`; `JobState` copies both to `JobResult`. `JobSummary` gains `outputMismatched` (true or left out), which the Jobs row shows as "output didn't match schema". A large `JobCompleted` already travels to peers as a `LedgerBatch` transfer, so the output reaches every computer with no new message, and `GET /api/jobs/{id}` returns it in `result.output`. A failed job keeps only its summary.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-065`](../../../specs/L2.md#l2-065-output-format-and-job-output) | [`L1-021`](../../../specs/L1.md) | A draft can carry `output: { format }`, `text` or `json`. The agent writes its answer to `TUTTI_OUTPUT_FILE`; after an exit with 0 the node reads it (UTF-8, at most 256 KiB), redacts it and, for `json`, parses it. Every computer returns it from `GET /api/jobs/{id}` as `result.output`. |
| [`L2-066`](../../../specs/L2.md#l2-066-json-output-that-matches-a-schema) | [`L1-021`](../../../specs/L1.md) | A `json` job can carry a JSON Schema of at most 64 KiB; the node checks it at submit (valid, no outside `$ref`), puts it in the preamble, and checks the output before the job ends; a mismatch fails the job with up to 20 plain errors. The job's page shows an **Output schema** section. |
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

### The output is checked against the schema

Outside references never reach the library; the output is checked on the computer that ran the job.

![The output is checked against the schema — Job output](diagrams/sequence-schema.png)

### A job writes JSON output

A missing, oversized or broken file fails the job with a plain summary.

![A job writes JSON output — Job output](diagrams/sequence.png)

## Notes

- Showing `result.output` on the job's page is not designed yet. The job's page shows the **Output schema** section ([Job page](../../web-ui/job-detail/README.md)) with the `tutti-schema-check` library component.
- A peer that predates this slice ignores `output` on `JobCompleted` but refuses a draft that has `output` (L2-046), so such a job runs only on updated computers.
- A schema comes from a member of the factory or an authenticated client. Its `pattern` regular expressions run on the computer that checks the output, and a badly written one can be slow; schemas are capped at 64 KiB, and the check runs once per job, after the agent has finished.

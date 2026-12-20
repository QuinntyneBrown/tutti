# 102 — Choose a job's output format and read its output

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 3 days

Epic: [100 — Client jobs API](100-epic-client-jobs-api.md)

## Goal

A job asks for text or JSON output. The agent writes its answer to `TUTTI_OUTPUT_FILE`, and the client reads it from `GET /api/jobs/{id}` as `result.output`, on any computer.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-065](../specs/L2.md#l2-065-output-format-and-job-output) — Output format and job output (AC1-AC6)
- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job: the draft gains `output.format`
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent: the preamble names the output file, and the result carries the output

## Design

- Detailed design, written at step 6: `docs/detailed-designs/jobs/job-output/README.md`

## Depends on

- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)
- [017 — Redact credentials from output and logs](017-redact-credentials.md)
- [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md)

## Scope

- `output.format` in the draft; `TUTTI_OUTPUT_FILE` in the agent's environment and in the preamble.
- After an exit with 0: read the file, check its size, redact it and, for JSON, parse it; the failure summaries of L2-065.
- `result.output` in `JobCompleted` (a large event goes as a chunked transfer, as today) and in `GET /api/jobs/{id}`.

## Out of scope

- Schemas: [103](103-json-output-schema.md).
- Output for a job that failed: it keeps only its summary, as today.
- Showing `result.output` on the job's page: the designs don't show it yet; the live output stays as it is.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-065 AC1**: Given `output: { format: "json" }` and an agent that writes `{"total": 3}` to `TUTTI_OUTPUT_FILE`, when the job succeeds, then `GET /api/jobs/{id}`, on this computer and on a peer, returns `result.output` equal to `{ "total": 3 }`.
- **L2-065 AC2**: Given the default format and an agent that writes nothing to the file and prints "done", when the job succeeds, then `result.output` is `"done"`.
- **L2-065 AC3**: Given `format: "json"` and an agent that writes `not json`, when it exits with 0, then the job is `Failed` with the summary "The output is not valid JSON: <reason>"; given it writes nothing, then the summary is "The agent wrote no output".
- **L2-065 AC4**: Given an output file larger than 256 KiB, when the agent exits with 0, then the job is `Failed` with the summary "The output is larger than 256 KiB".
- **L2-065 AC5**: Given `output: { format: "xml" }`, when the draft is posted, then the response is `400` with an error keyed `output.format`.
- **L2-065 AC6**: Given an agent writes the value of `GITHUB_TOKEN` into its output file, when the output is stored, then `result.output` shows `[REDACTED]` in its place.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-065 Implemented; L2-020 (the draft gains `output`) and L2-030 (the preamble names the output file; the result carries the output)
- [x] 2. Journeys updated at start — J19 stays 19 days; 55% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change: the client reads the output from the API; the designs don't show it on the job's page
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change: the client reads the output from the API; the designs don't show it on the job's page
- [x] 5. Design system updated (UI) — N/A: no visible change: the client reads the output from the API; the designs don't show it on the job's page
- [x] 6. Detailed design written — [jobs/job-output](../detailed-designs/jobs/job-output/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `JobOutputTests.cs` (14 tests, two nodes for AC1): first the run request had no environment, then every test failed on the missing `output` (unknown property, no `TUTTI_OUTPUT_FILE`, no `result.output`)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Decisions made while building it:
  - The output file is `.tutti-output` in the workspace; in a git checkout it is added to `.git/info/exclude`, so `pushBranch` never pushes it. It is cleared before each attempt.
  - A JSON output is redacted before it is parsed, so a credential inside a JSON string becomes `[REDACTED]` and the value still parses.
  - Every job gets the preamble line and, with the default format, an output (its summary when the agent wrote nothing), so a client reads `result.output` the same way for every job.
  - The format is not part of the dedup identity: the same prompt asked again with another format is the same work.

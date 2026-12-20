# 103 — Check JSON output against a schema before finishing

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 2.5 days

Epic: [100 — Client jobs API](100-epic-client-jobs-api.md)

## Goal

A job asks for JSON that matches a JSON Schema. Tutti checks the schema when the job is posted, and checks the output against it before the job finishes. Output that does not match fails the job, with the errors, and the job's page says why in plain words.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-066](../specs/L2.md#l2-066-json-output-that-matches-a-schema) — JSON output that matches a schema (AC1-AC6)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/jobs/job-output/README.md` (schemas)
- Magic Patterns: the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen's **Output schema** section (jobs `schema-mismatch`, `callback-sent` for Matched, `running` for Not checked yet, `from-app` for no schema), and the row's "output didn't match schema" in the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen.

## Depends on

- [102 — Choose a job's output format and read its output](102-output-format-and-read-output.md)
- [099 — The Jobs page and the job's page show each job's client](099-jobs-page-shows-client.md)

## Scope

- Checking the schema at submit: the draft 2020-12 meta-schema, at most 64 KiB, `$ref` only inside the schema; error codes `output-schema-invalid` and `output-schema-external-ref`.
- The schema in the preamble.
- Checking the output on the computer that ran the job, before it writes `JobCompleted`; `result.outputErrors`, at most 20, each with a JSON Pointer path and a plain sentence.
- A .NET JSON Schema library that supports draft 2020-12 and can refuse external references, chosen in the design.
- The job's page: the **Output schema** section, naming the schema by its `title`; the row's "output didn't match schema".

## Out of scope

- Asking the agent to try again after a mismatch; a client can submit the job again.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-066 AC1**: Given a schema that requires an integer `total`, and an agent that writes `{"total": 3}`, when it exits with 0, then the job is `Succeeded` with `result.output` equal to `{ "total": 3 }`.
- **L2-066 AC2**: Given the same schema and an agent that writes `{"total": "three"}`, when it exits with 0, then the job becomes `Failed`, without ever being `Succeeded`, with the summary "The output does not match the schema" and an item in `result.outputErrors` whose `path` is `/total`.
- **L2-066 AC3**: Given a `schema` that is not a valid JSON Schema, such as `{"type": 5}`, when the draft is posted, then the response is `400` with error code `output-schema-invalid`; given a schema with `"$ref": "https://example.com/s.json"`, then the response is `400` with error code `output-schema-external-ref`, and no request leaves the node.
- **L2-066 AC4**: Given a schema larger than 64 KiB, or a `schema` with `format: "text"`, when the draft is posted, then the response is `400` with an error keyed `output.schema`.
- **L2-066 AC5**: Given a job with a schema, when its agent starts, then the preamble contains the schema.
- **L2-066 AC6**: Given a job that failed its schema, when its page is open, then its Output schema section reads **Didn't match** and lists each error's sentence, and its Jobs row reads "output didn't match schema"; given a job without a schema, then the section reads "No schema was asked for, so the output isn't checked."

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-066 Implemented
- [x] 2. Journeys updated at start — J19 stays 19 days; 68% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — Job Detail `SchemaSection` (the four states, MP job 1d90's reasons) and the Factory row's follow-up match AC6; the copy follows L2-066 where Magic Patterns says the output "was still sent"
- [x] 4. HTML mocks match the design (UI) — the Output schema section on every `pages/job` state, the new `pages/job/schema-mismatch`, and "output didn't match schema" on a row in `pages/factory/clients`; differences in [docs/mocks/README.md](../mocks/README.md)
- [x] 5. Design system updated (UI) — new [Schema check](../design-system/components/schema-check.html) page and `tutti-schema-check` in `@tutti/components`; the job-list page notes the follow-up
- [x] 6. Detailed design written — [jobs/job-output](../detailed-designs/jobs/job-output/README.md) (schemas, `OutputSchemas`, a new sequence diagram) and [web-ui/job-detail](../detailed-designs/web-ui/job-detail/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `JobOutputSchemaTests.cs` (13 tests): first `output.schema` was an unknown property; the app's job page, row and `tutti-schema-check` specs; e2e axe and 320 px checks on a mismatched job
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The design's sample mismatch (job 1d90) is Succeeded. The specs fail the job instead, so a client that checks only the status never takes output that breaks its schema; the output is still sent, marked as not matching, as the design says. The mocks show the job as Failed.
- Decisions made while building it:
  - The library is JsonSchema.Net 7.4.0 (MIT, draft 2020-12), pinned exactly and used only in `OutputSchemas`.
  - Outside references are refused by walking the schema for `$ref` and `$dynamicRef` before the library parses it, so no fetch can happen; a `$schema` other than draft 2020-12 is refused as invalid.
  - Errors are written per keyword (`required`, `enum`, `const`, `type`, bounds, lengths, `pattern`, extra properties), with a plain fallback for any other keyword.
  - A mismatch skips the push, as an unreadable output does (L2-065).

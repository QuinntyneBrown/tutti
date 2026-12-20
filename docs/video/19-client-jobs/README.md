# 19 · Run jobs from a client program (J19)

> **Runtime** 1:30 · **Audience** Tutti users and contributors · [J19](../../journeys.md) · [Issue 153](../../issues/153-film-j19.md)

[Watch the video](19-client-jobs.mp4) · [Film page](slides.html) · [Audio](19-client-jobs.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

The live job has no schema. Illustrated requests show how to submit a constrained job and inspect a structured response. All requests assume bearer authentication.

## Run sheet

| Time | Scene | On screen |
| --- | --- | --- |
| 0:00–0:10 | Journey 19 | Run a job from a client |
| 0:10–0:22 | Authenticated request · example | Define the task |
| 0:22–0:34 | Submission · example | Keep the job identifier |
| 0:34–0:46 | Job details · illustrated | Check who sent it and why it waits |
| 0:46–0:56 | Job details · existing job | Check the output contract |
| 0:56–1:08 | Example · three invoices | Read the answer |
| 1:08–1:20 | Cancellation · example | Confirm the outcome |
| 1:20–1:30 | Journey 19 · remember | One request. One result. |

## Sources

[Live installation](https://tutti.local) · [Capture instructions](shots.mjs) · [Series build](../README.md#making-one)

[schema](shots/schema.png)

- [L2-062 · Clients submit jobs and see only their own](../../specs/L2.md#l2-062-clients-submit-jobs-and-see-only-their-own)
- [L2-064 · Job time limit](../../specs/L2.md#l2-064-job-time-limit)
- [L2-065 · Output format and job output](../../specs/L2.md#l2-065-output-format-and-job-output)
- [L2-066 · JSON output that matches a schema](../../specs/L2.md#l2-066-json-output-that-matches-a-schema)
- [L2-067 · Clients cancel their own jobs](../../specs/L2.md#l2-067-clients-cancel-their-own-jobs)
- [L2-068 · One idempotency key, one job](../../specs/L2.md#l2-068-one-idempotency-key-one-job)

[Client API guide](../../client-api/README.md) · [OpenAPI](../../client-api/openapi.yaml) · [Example clients](../../client-api/examples/)

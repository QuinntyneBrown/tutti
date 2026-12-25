# 314 — Give chosen jobs a named sign-in

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

A step can sign in to an app such as the studio admin site with credentials that stay on the owner's computer and out of prompts.

## Requirements

- [L2-289](../specs/L2.md#l2-289-named-sign-ins-for-jobs) — Named sign-ins for jobs
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Upload and download workflows

## Design

- [Job access](../detailed-designs/agents/job-access/README.md)

## Acceptance criteria

1. In Settings, the owner saves a sign-in with a name, its values and the workflows allowed to use it. The values go to the operating system's credential store and are never shown again.
2. A step asks for a sign-in by name. Only computers that hold it can take the job, and readiness names what is missing before the run starts.
3. Only a job that asked for the sign-in, from an allowed workflow, gets its values, as environment variables for that attempt.
4. The values are never in prompts, the ledger, peers, exports, logs or client answers. They are redacted from output whatever the variables are called, and a published file that contains one is refused.
5. Changing or deleting a sign-in applies to the next attempt. The owner can see which runs used it and when.
6. A client token cannot create, read or choose sign-ins beyond those in a workflow it may start.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — [Business app workflows · 309](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=bxubt9FttUzqhBHyx4bvKa)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, the pages use existing components and tokens
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).

What the code does today, read at `034f8a29` (0.1.235):

- Agents inherit the node's environment, so a variable set there reaches every job. `JobWorker` adds only its own and Git's variables.
- Redaction covers known token formats and variables whose names contain `TOKEN`, `KEY`, `SECRET` or `PASSWORD`. A sign-in needs its exact values covered.
- An agent can still misuse a sign-in it was given. Recommend an account with the least access that works.

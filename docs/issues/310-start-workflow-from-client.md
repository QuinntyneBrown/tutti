# 310 — Start a saved workflow from a client program or the command line

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Another program, such as a studio app that has just finished a photo session, can start a saved workflow and follow it without the owner opening Tutti.

## Requirements

- To be added (L2-NNN)
- [L2-060](../specs/L2.md#l2-060-sign-in-with-a-client-token) — Sign in with a client token
- [L2-062](../specs/L2.md#l2-062-clients-submit-jobs-and-see-only-their-own) — Clients submit jobs and see only their own
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Upload and download workflows

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md) — to be updated

## Acceptance criteria

1. The owner allows a named client token to start chosen saved workflows. No token can start any workflow by default, including tokens that exist today.
2. Given an allowed token, a client starts the workflow with values for its parameters and gets the run ID. Missing or unknown parameters are refused with a clear reason and nothing starts.
3. The same idempotency key returns the same run, also after a restart.
4. The client can read the status, follow the progress and get a signed callback for runs it started. It cannot see, change or start any others, continue a pause, or read or edit templates.
5. `tutti` can start an allowed workflow, pass parameters, and wait for or follow the run, with the exit codes it uses for jobs.
6. Revoking the token or removing the permission stops new starts at once. Runs already started keep going and show which client started them.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).

What the code does today, read at `034f8a29` (0.1.235):

- Every route in `WorkflowEndpoints.cs` requires the owner. L2-097 AC3 answers 403 to a client token on workflow endpoints.
- `tutti` has `submit`, `jobs`, `wait`, `follow` and `cancel` for jobs, and nothing for workflows.
- One-time and recurring schedules already exist ([182](182-scheduled-work.md)). This slice adds starting on an event.

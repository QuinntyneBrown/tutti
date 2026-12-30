# ADR-0003 — No self-imposed guardrails on authorized delivery

**Status:** Accepted
**Date:** 2026-12-30

## Context

A visual parity workflow instructed every worker to stop at artifacts. Its comparison stage could also stop on the very differences it was meant to fix. A successful run could leave the target branch unchanged.

## Decision

Authorized implementation includes delivery to the intended destination. Workflow authors must remove invented restrictions wherever introduced, including generated prompts, saved definitions and regression tests. Preserve the user's scope, real permissions, required checks, branch protections and concurrent changes.

For GitHub implementation steps, start the prompt with `@github-checkpoints`, specify the authorized remote and branch, then use `@task` and the implementation request. Tutti schedules a publication-capable worker and verifies the reported commits. Use a normal push and verify each SHA at the tip or in remote ancestry. A separate job branch is only appropriate when requested.

Publish tested increments as they become ready. Diagnostic artifacts supplement delivery. Missing evidence limits the claim that can be made for the affected case. It does not prevent unrelated improvements. A genuine no-change assessment should report its evidence without creating an empty commit.

## Consequences

Check active run definitions separately from templates. Before replacing a run, reconcile any prior publication and preserve useful evidence. Report delivered changes, outstanding work and concrete blockers separately. A passing workflow test alone cannot establish delivery.

[Issue 480](../../issues/480-authorized-delivery.md)

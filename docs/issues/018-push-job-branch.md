# 018 — Push the job branch

**Status:** Open · **Type:** Slice · **Journey:** J08 · **Effort:** 2 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

A job with `pushBranch: true` that made commits ends with `tutti/<jobId>` pushed and its head commit in the result.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-027 — Run the agent (AC5)

## Design

- Detailed design to write: `docs/detailed-designs/agents/push-branch/README.md`

## Depends on

- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)

## Scope

- Push through the user's git credentials; result fields `branch` and `headCommit`.
- A push failure fails the job with a clear summary.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-027 AC5 against a local bare remote.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

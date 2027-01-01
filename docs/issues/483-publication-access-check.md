# 483 — Check publication access when a retained checkout falls behind

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Resume publication after another contributor advances the target branch without mistaking stale HEAD for denied access.

## Requirements

- [L2-030 AC7](../specs/L2.md#l2-030-run-the-agent) — Publication preflight

## Design

- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A for worker instructions)
- [x] 4. HTML mocks match the design (N/A for worker instructions)
- [x] 5. Design system updated (N/A for worker instructions)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

M5 job f6e559c4-abd1-4747-9f3d-57fe6fe668dc switched from agy after a usage limit. Codex stopped on a dry run from 91df54b to main at 3a50ce1. Git confirmed the former is an ancestor of the latter. The worker checked the fetched ref correctly but gave the agent ambiguous instructions to check again and stop on any failure. No app edit occurred on this attempt.

Both Codex input paths failed the new acceptance assertion before the fix. All 39 worker tests then passed. A separate clone reproduced the stale dry-run rejection and passed the fetched-ref check, fast-forward to 5cb4999 and HEAD dry run. The original checkout was clean and one commit behind its fetched target.

Two browser cases timed out with six workers. All 371 pre-push cases passed on rerunning npm test with two Playwright workers and unchanged timeouts. The provider switch worked as designed. This fix changes worker instructions only.

On 2027-01-01 the M5 checkout on main at 4d23737 passed the HEAD publication dry run. Verified 87453513 on Tutti origin/main. The dependent Coaching audit 06be4eb5 remains blocked. No change to the original placement or dependency graph.

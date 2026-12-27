# 339 — Clean up Tutti with its own workflow

**Status:** Open · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

Tutti says which versions it supports, and code that only older versions needed is gone.

## Requirements

- To be added (L2-NNN)
- [L2-253](../specs/L2.md#l2-253-pre-push-test-budget) — Pre-push test budget

## Design

- To be written: the support policy of this repository

## Today

`package.json` asks for Node.js 20 or later, and the projects target .NET 10. I found no file that lists the supported browsers, Windows, macOS and Linux versions, agent versions, or how old a peer in the factory may be.

## Acceptance criteria

1. `.agents/support-policy.yaml` lists the supported versions of Node.js, browsers, Windows, macOS, Linux, each agent and Tutti peers, with a reason for each. The owner approves it.
2. The README names the supported versions and links to the policy.
3. Code for older peers, older databases and older agents stays while the policy covers them, and has a `@remove-when` condition.
4. The workflow of [337](337-code-cleanup-workflow.md) runs on this repository. The owner chooses what goes. `npm test` passes after each change, with no test weakened or removed only to pass.
5. The report is published and linked here. Wrong candidates are listed too, with what was changed in the workflow because of them.
6. A monthly schedule is offered to the owner, not created without a yes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, no visible change
- [ ] 4. HTML mocks match the design (UI) — N/A, no visible change
- [ ] 5. Design system updated (UI) — N/A, no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [332 — Keep code lean with cleanup runs](332-epic-code-cleanup.md).
- Needs [337](337-code-cleanup-workflow.md).
- This is also its real test: a repository that the owner knows well, with old formats that must keep working.
- Node.js 20 reached the end of its support in April 2026, so the minimum is a first question for the policy.
- Compare with the 371 test cases of the push gate before and after.

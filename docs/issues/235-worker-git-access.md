# 235 — Let workers commit and push GitHub checkpoints

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 1 day

## Goal

Let the signed-in user publish from every eligible Codex worker. Catch a missing Git identity or inaccessible remote before a worker implements an issue.

## Requirements

- [L2-028 — Agent profiles](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution)
- [L2-030 — Run the agent](../specs/L2.md#l2-030-run-the-agent)
- [L2-113 — GitHub publication checkpoints](../specs/L2.md#l2-113-github-publication-checkpoints)

## Design

- [Codex publication jobs](../detailed-designs/agents/agent-profiles/README.md#git-publication)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Update the agent and publication requirements
- [x] 2. Update J08
- [x] 3. Magic Patterns is N/A because only worker execution changes
- [x] 4. HTML mocks are N/A because no screen changes
- [x] 5. Design system is N/A because no controls change
- [x] 6. Describe the launch, Git checks and failure path
- [x] 7. Observe failing acceptance tests, implement and run `npm test`
- [x] 8. Update statuses and publish to main

## Notes

A successful host clone and regular heartbeats hid failures in the CLI. On macOS and Windows, Codex could edit the checkout but could neither update `.git/FETCH_HEAD` nor reach GitHub. Each computer needs its own Git identity and GitHub authorization. Never copy credentials through a job.

Nine assertions failed before the fix. The focused suite then passed both Codex input paths, Git failure reporting, client rejection and propagation to generated jobs. A real Git test used two clones of one local bare remote. It preserved a concurrent push, rebased the second worker’s commit, verified both commits on main and detected a missing push destination. Check each installed worker separately after updating it.

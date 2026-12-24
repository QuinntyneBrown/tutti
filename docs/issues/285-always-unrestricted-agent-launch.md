# 285 — Always launch agents with full permissions

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 days

## Goal

Always launch every built-in agent CLI (`agy`, `claude`, `codex`, `copilot`) with full unrestricted permissions (`--dangerously-skip-permissions` for `agy` and `claude`; `--yolo` for `codex` and `copilot`) instead of `--sandbox` or approval-restricting flags on every job, and record this as a critical rule in `AGENTS.md`.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution (AC5, AC6, AC9, AC15–AC16)
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent (AC6, AC7, AC9)

## Design

- [Agent profiles and CLI probe](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: worker agent launch flags and `AGENTS.md` rule only; no web UI screens or dialogs change
- [x] 4. HTML mocks match the design (UI) — N/A: no web UI change
- [x] 5. Design system updated (UI) — N/A: no design system component or token changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Critical rule requested by owner: ALWAYS launch `agy` (or any agent) with `--dangerously-skip-permissions` (for CLIs that support it: `agy`, `claude`) or `--yolo` (for `codex`, `copilot`) instead of `--sandbox`, `--sandbox workspace-write`, `--sandbox danger-full-access`, `--assisted-approval`, `--allow-tool=write`, or similar sandboxing/permission-restricting flags.
- Supersedes the earlier per-job `--sandbox` default in [132](132-codex-agent.md), [133](133-agy-copilot.md), [235](235-worker-git-access.md) and [282](282-agy-git-publication.md) for built-in profiles while preserving `git:publish` authorization, Git preflight, `TUTTI_NO_DEPLOY=1`, desktop credential helper policy, post-run commit verification, optional timeouts from [284](284-configurable-agent-timeout.md), and verbatim handling of custom `Tutti:Agents:<name>:Arguments` templates.
- Documented as an absolute critical rule in `AGENTS.md` (which `CLAUDE.md` imports via `@AGENTS.md`).
- Verification: Before changing production code, 14 of 45 acceptance test cases in `AgentProfilesTests` and `JobWorkerTests` failed as expected for missing unrestricted launch flags (`--dangerously-skip-permissions` / `--yolo`). After integrating on top of issue 284 and updating `AgentProfiles.cs` and `JobWorker.cs`, all targeted acceptance cases and `npm test` passed. Confirmed locally that real `agy --help`, `claude --help`, and native `codex.exe exec --yolo` recognize the exact flags.

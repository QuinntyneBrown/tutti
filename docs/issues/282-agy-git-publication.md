# 282 — Let Antigravity workers publish Git commits

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 days

## Goal

Let the signed-in user publish Git commits from Antigravity (`agy`) workers on owner-authorized publication jobs (`git:publish` / `@github-checkpoints`), matching built-in Codex and Claude without weakening ordinary sandboxed jobs.

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution (AC14–AC15)
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent (AC7, AC9)

## Design

- [Agent profiles — Git publication](../detailed-designs/agents/agent-profiles/README.md#git-publication)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: worker agent launch only; no web UI screens or dialogs change
- [x] 4. HTML mocks match the design (UI) — N/A: no web UI change
- [x] 5. Design system updated (UI) — N/A: no design system component or token changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Found on 2026-12-24 on `LAPTOP-C0RT0N4M` when job `2b0aff32-83da-4ad7-be81-352fd979aea6` completed a 27-minute build with `agy`, staged all 45 files, and then died at the final `git commit ...; git push origin HEAD:main` step.
- Root cause: `AgentProfile.Antigravity` was omitted from `SupportsPublication` and from `AgentArguments.Build(..., publish: true)` in `backend/src/Tutti.Node/Agents/AgentProfiles.cs`. Under `--sandbox --mode auto --print`, Windows blocks `.git/index.lock` and network access inside the sandbox, and unattended `--print` mode auto-denies `BypassSandbox: true` for `git push`.
- For owner-authorized publication jobs (`git:publish`), built-in `Antigravity` replaces `--sandbox` with `--dangerously-skip-permissions` while preserving `--mode auto`, optional `--model={model}`, `--print`, and custom argument templates, and keeping ordinary jobs on `--sandbox`.
- Verification: `Antigravity_publication_grants_full_access_and_preserves_ordinary_sandbox` failed before the change, then passed along with all 158 cases in `JobWorkerTests`, `AgentProfilesTests`, and `WorkflowTests`; `npm test` passed (371/1856 pre-push cases across tooling, .NET, Angular, and Playwright). Confirmed directly with real `agy.exe --mode auto --dangerously-skip-permissions --print` pushing a commit to a bare Git remote (`EXIT=0`).

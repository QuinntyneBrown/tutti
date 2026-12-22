# 207 — Keep Windows jobs running without crash dialogs

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 1 day

## Goal

A background tool that crashes during a job should exit without asking the person at the computer to terminate or debug it. When a sandbox blocks browser verification, the agent should report what it could check and what remains unverified.

## Requirements

- [L2-030 — Run the agent](../specs/L2.md#l2-030-run-the-agent)
- [L2-031 — Run in the user's session](../specs/L2.md#l2-031-run-in-the-users-session)

## Design

- [Local job worker](../detailed-designs/agents/job-worker/README.md)
- [Windows logon task and tray](../detailed-designs/service/windows/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A — Windows owns the crash dialog. No Tutti screen changes.
- [x] 4. HTML mocks match the design (UI) — N/A — the worker and tray change process behaviour only.
- [x] 5. Design system updated (UI) — N/A — no component or token changes.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing, with `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated, pushed to `main`

## Notes

In Screenshot 2026-12-22 074603, Windows reported breakpoint `0x80000003` in `chrome-headless-shell.exe`. The system event at 07:45:34 matches the address in the dialog. During “Build HTML mocks from the designs”, Codex retried a failed Playwright launch with standalone Chromium builds. Chromium logged a fatal access denial opening its Mojo channel. The same job triggered three popups across two attempts.

Keep the workspace sandbox, normal browser tests, output capture and exit handling intact. Scope the fix to Tutti processes and leave the owner's Windows settings alone.

## Verification

The new acceptance tests first failed on both built-in Codex input paths. All 19 worker tests passed after the change. The Windows integration test read only the shutdown flag in a grandchild before the fix and both the shutdown and crash flags afterwards. All six selected process integration tests passed.

In a separate Windows check, an isolated process raised a breakpoint under the same job policy and exited with `0x80000003` without an Application Popup event. The original browser launch still requires sandbox access. No Windows settings changed.

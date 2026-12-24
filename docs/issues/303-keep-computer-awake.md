# 303 — Keep the computer awake while work remains

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 1 day

## Goal

A laptop left running overnight does not go to sleep in the middle of a workflow.

## Requirements

- [L2-280](../specs/L2.md#l2-280-staying-awake-while-work-remains) — Staying awake while work remains
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle

## Design

- [Service lifecycle](../detailed-designs/service/lifecycle/README.md)

## Acceptance criteria

1. Given a job is running here, or this computer is coordinating an active workflow, then prevent idle sleep. Release it within a minute of the work ending.
2. Allow the display to sleep.
3. On battery, hold only above a configurable charge. Settings has an off switch and shows when sleep is being held.
4. Given the computer slept anyway, then record the gap on affected jobs and in the run score.
5. Cover macOS, Windows and Linux. A crash of the node leaves no hold behind.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — Settings uses the existing setting row and number field
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- No sleep assertion exists in the node or the installers (no `caffeinate`, `SetThreadExecutionState` or `systemd-inhibit`).
- The originating computer matters most. It alone advances the workflow, processes generated tasks and runs schedules (`WorkflowScheduler`), so a run stops progressing past those points while it sleeps, even if peers are awake.
- Closing a laptop lid can still force sleep. Say so in Settings.

## Result

Shipped as [L2-280](../specs/L2.md#l2-280-staying-awake-while-work-remains).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states settings-awake, settings-awake-off and score-slept.
- The choices, the battery readers, the gap and the helper commands are tested. The holds themselves were **not** tried on a real Mac, Windows or Linux desktop here. On a Mac, check with `pmset -g assertions` while a job runs. On Windows use `powercfg /requests`, and on Linux `systemd-inhibit --list`.
- A run whose only queued job no computer can take still counts as active and keeps the computer awake, within the battery limit.

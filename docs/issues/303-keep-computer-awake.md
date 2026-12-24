# 303 — Keep the computer awake while work remains

**Status:** Open · **Type:** Slice · **Journey:** J16 · **Effort:** 1 day

## Goal

A laptop left running overnight does not go to sleep in the middle of a workflow.

## Requirements

- To be added (L2-NNN)
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle

## Design

- [Service lifecycle](../detailed-designs/service/lifecycle/README.md) — to be updated

## Acceptance criteria

1. Given a job is running here, or this computer is coordinating an active workflow, then prevent idle sleep. Release it within a minute of the work ending.
2. Allow the display to sleep.
3. On battery, hold only above a configurable charge. Settings has an off switch and shows when sleep is being held.
4. Given the computer slept anyway, then record the gap on affected jobs and in the run score.
5. Cover macOS, Windows and Linux. A crash of the node leaves no hold behind.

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

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- No sleep assertion exists in the node or the installers (no `caffeinate`, `SetThreadExecutionState` or `systemd-inhibit`).
- The originating computer matters most. It alone advances the workflow, processes generated tasks and runs schedules (`WorkflowScheduler`), so a run stops progressing past those points while it sleeps, even if peers are awake.
- Closing a laptop lid can still force sleep. Say so in Settings.

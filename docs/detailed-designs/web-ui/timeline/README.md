# Coordinated timeline and event tracks — Detailed design

## Purpose

Implements [L2-231](../../../specs/L2.md#l2-231-coordinated-timeline-and-event-tracks) for [Issue 231](../../../issues/231-cupola-timeline.md) under Epic 212.

## Architecture

![Timeline component overview](diagrams/timeline.png)

- `timeline-model.ts`: pure coordinate helpers (`computeAxisTicks`, `percentForTime`, `spanPercentForEvent`) guaranteeing identical percentage alignment between `TimeAxis` ticks and `EventTrackView` markers.
- `TimeAxis` (`tutti-time-axis`): renders ticks and mono UTC timestamps (`HH:MM:SS`) across the active bounds.
- `EventTrackView` (`tutti-event-track-view`): positions point and duration events along `0–100%` of its bounds, emitting `selectedEventIdChange` on pointer/keyboard activation and supporting semantic tones.
- `TimeStripRow` (`tutti-time-strip-row`): pairs a row label, height resize handle (keyboard `ArrowUp`/`ArrowDown` + step controls, disabled when `restricted`), and an aligned `EventTrackView`.
- `TimeStripView` (`tutti-time-strip-view`): coordinates shared axis, mode toggle (`fixed` / `realtime`), global vs independent range toggle (`useIndependentBounds`), and independent range shift/zoom controls that emit `independentBoundsChange` without mutating `globalBounds`.

## Verification

- Acceptance test: `frontend/projects/tutti/src/app/timeline.spec.ts` exercises axis/event alignment, row resizing, mode switching, event selection, independent bounds leaving global bounds unchanged, and restricted mode through `@tutti/components`.

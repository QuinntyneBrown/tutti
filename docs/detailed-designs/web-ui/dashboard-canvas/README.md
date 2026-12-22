# Dashboard canvas

## Overview

An author arranges multiple live [object views](../../../design-system/components/dashboard-canvas.html) without changing the saved layout. The host authorizes objects, registers components and persists commits.

## Description

Normalize sizes before origins to fit integer cells within 12 × 12. Track unique frame IDs. A linked signal resets the draft when layout changes. Compare geometry to the normalized original to disable Save after reversing an edit. Selection lifts a frame without reordering data. Avoid overlapping frames where possible. The title and corner own pointer capture and keyboard events, leaving embedded controls independent. Compute pointer displacement from the starting rectangle and measured grid. Abort interrupted gestures and ignore stale pointer events after reload.

Resolve object types only through a trusted map. Angular destroys the outlet when its frame disappears or the view class changes. Missing keys keep the geometry editable. Save returns copies, so the host can persist asynchronously and acknowledge with a fresh layout. Cancel restores the last input. No routes, storage, services or dynamic markup.

## Requirements

[L2-228](../../../specs/L2.md#l2-228-dashboard-canvas) AC1 covers view lifetime, AC2 edits, AC3 persistence and AC4 local scrolling and focus under [L2-055](../../../specs/L2.md#l2-055-responsive-layouts) and [L2-056](../../../specs/L2.md#l2-056-accessibility).

## Diagrams

![Context](diagrams/context.png)

![Container](diagrams/container.png)

![Component](diagrams/component.png)

![Classes](diagrams/classes.png)

![Edit](diagrams/edit.png)

![Release](diagrams/release.png)

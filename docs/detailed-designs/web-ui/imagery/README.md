# Image history with annotations and orientation — Detailed design

## Purpose

Implements [L2-230](../../../specs/L2.md#l2-230-image-history-with-annotations-and-orientation) for [Issue 230](../../../issues/230-cupola-imagery.md) under Epic 212.

## Architecture

![Imagery component overview](diagrams/imagery.png)

- `imagery-model.ts`: defines `ImageryFrame`, `ImageryAnnotation`, `ImageryTransform`, and `sortImageryFrames` so out-of-order frame arrivals always display in chronological timestamp order.
- `ImageryView` (`tutti-imagery-view`): hosts the transformed stage (`translate(panX, panY) scale(zoom)`), viewport indicator, brightness/contrast controls (composing unchanged `RangeSlider` from Issue 215), `Compass`, `AnnotationsLayer` and `ImageryTimeView`. Placing the `<img>` and `<tutti-annotations-layer>` inside the same transformed stage guarantees annotation alignment across zoom, pan and container resize.
- `ImageryTimeView` (`tutti-imagery-time-view`): displays chronologically sorted thumbnails with `ArrowLeft`/`ArrowRight`/`Home`/`End` keyboard navigation and selection emission.
- `AnnotationsLayer` (`tutti-annotations-layer`): renders percentage-anchored regions (`x`, `y`, `width`, `height` in `0..100`) with keyboard-accessible selection (`aria-pressed`) and optional region creation when not restricted.
- `Compass` (`tutti-compass`): renders an SVG rose with cardinal marks, heading pointer, optional sun vector and numeric degree readout.

## Verification

- Acceptance test: `frontend/projects/tutti/src/app/imagery.spec.ts` exercises out-of-order frame sorting, keyboard strip navigation, zoom/pan/reset + overlay alignment, brightness/contrast sliders, annotation selection, compass heading, restricted mode and missing imagery through `@tutti/components`.

# Resizable factory page panels

## Overview

[290](../../../issues/290-draggable-factory-dividers.md) lets the owner drag the two dividers of the factory page: Computers against the Jobs and Activity column, and Jobs against Activity.

## Description

`Splitter` gains three things, with defaults that keep `SplitWorkspace` and other users as they were. `orientation` picks left and right (the default) or up and down, for the pointer axis, the arrow keys and `aria-orientation`. `variant="line"` draws a 1px line with a grab area about 9px wide, accent on hover, focus and drag. `restore` fires on double-click. `size` is always the size of the pane before the line. A drag captures the pointer, so it continues away from the line, and cancels the pointer's default so no text is selected.

`FactoryLayout` takes the second side panel in a `[tuttiLayoutBottom]` slot. With `resizable`, from 992 px (`matchMedia`), it observes its own size and the column's, puts a splitter between the columns and one between Jobs and Activity, and draws them as 1px grid tracks in place of the 1px gaps. Its two models are the Computers width and the Activity height in pixels; `null` is the default (5:7 and 14rem), which sets no inline style, so the page looks as before. Width and Activity height are stored, rather than the position of each line, so a window resize keeps the fixed panels and gives the rest to Jobs.

The shown size is the stored one clamped to the space: Computers at least 360px, the other column 560px, Activity 96px, Jobs 280px or its default height when the window makes that smaller. Clamping does not change the stored value, so a larger window brings it back.

`FactoryPanes` keeps both values in `localStorage` under `tutti.factory.panes`. A missing, unparsable or non-positive value counts as `null`, and a browser that refuses storage keeps the sizes until the page closes. Double-click sets `null`.

Under 992 px there are no splitters, the grid keeps its gaps and the panels stack.

## Requirements

[L2-268](../../../specs/L2.md#l2-268-resizable-factory-page-panels), [L2-055](../../../specs/L2.md#l2-055-responsive-layouts) and [L2-056](../../../specs/L2.md#l2-056-accessibility) trace to [L1-018](../../../specs/L1.md#l1-018-accessibility-and-responsive-design).

## Diagrams

![component](diagrams/component.png)

![classes](diagrams/classes.png)

![resize](diagrams/resize.png)

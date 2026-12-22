# Split workspace and status strip

## Overview

[217](../../../issues/217-cupola-shell.md) adds two standalone views to the browser library. The host owns routing, status data, dialogs and persistence. See the [composition](../../../design-system/patterns/navigation.html#workspace).

## Description

Observe the available content width after render and disconnect on destruction. Keep all four slots mounted. At 992 px insert two existing Splitters between the panes. Clamp each displayed model separately. The left separator reports navigation width. The right reports its boundary measured from the left, so subtract the reported position from available width to obtain inspector width. This keeps pointer and arrow direction consistent. No animation or storage is needed.

Sort a copy of the entries by ascending priority, keyed by host ID. Render labels as escaped text in a polite status region. A missing list produces no visible chrome. Replacing the array refreshes ordering without mutating host data.

## Requirements

[L2-217](../../../specs/L2.md#l2-217-split-workspace-and-status-strip), [L2-055](../../../specs/L2.md#l2-055-responsive-layouts) and [L2-056](../../../specs/L2.md#l2-056-accessibility) trace to [L1-018](../../../specs/L1.md#l1-018-accessibility-and-responsive-design).

1. Given projected navigation, work, inspector and status content in at least 992 px of space, dragging either separator or using arrows, Home and End adjusts its pane independently within 160–360 px. Moving right shrinks the inspector.
2. Below 992 px, stack the same content without resize stops or page overflow. Restore both widths on return. Keep keyboard focus visible in both themes.
3. Given changing host entries, show lower priority numbers first, preserve input order for ties, wrap long text and omit the strip when empty. Keep About and licence examples in existing surfaces.

## Diagrams

![context](diagrams/context.png)

![container](diagrams/container.png)

![component](diagrams/component.png)

![classes](diagrams/classes.png)

![resize](diagrams/resize.png)

![status](diagrams/status.png)

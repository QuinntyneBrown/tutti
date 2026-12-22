# Navigate an object tree

## Overview

A workspace supplies roots and children to ObjectTree. The host owns routing, commands and pane width. No factory service or persistent storage enters the library.

## Description

Flatten visible nodes in preorder. Key each row by the JSON array of IDs so punctuation and shared leaves are safe. Track focus separately from selection. Keep rows mounted during refresh, reconcile survivors by path and fall back to a visible ancestor if a row disappears. Ignore superseded requests. Closing and reopening a failed branch retries it.

Selectable emits the path and anchors keyboard commands at the row. The splitter captures one pointer, applies horizontal displacement to the starting width and clamps it like a key press. The host reserves handle space and lets the tree shrink.

## Requirements

[L2-216](../../../specs/L2.md#l2-216-object-tree-navigation) covers paths, recovery and bounds. [Responsive layout](../../../specs/L2.md#l2-055-responsive-layouts) and [accessibility](../../../specs/L2.md#l2-056-accessibility) apply to the [example](../../../design-system/components/object-tree.html).

## Diagrams

The user opens a path in Tutti.

![Context](diagrams/context.png)

The browser hosts the library.

![Containers](diagrams/container.png)

The pane connects separate controls.

![Components](diagrams/component.png)

Paths identify node occurrences.

![Classes](diagrams/classes.png)

Refresh keeps visible rows until the resolver returns.

![Refresh](diagrams/refresh.png)

Keyboard and pointer share one clamp.

![Resize](diagrams/resize.png)

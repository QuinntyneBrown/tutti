# Selection inspector

## Overview

[Issue 221](../../../issues/221-cupola-inspectors.md) adds a host-controlled view to the inspector slot of SplitWorkspace. [Design and API](../../../design-system/components/inspector.html).

## Description

The host supplies immutable snapshots and authorizes persistence by item ID. Numeric samples are windowed to the last 30 before scaling into a 200 × 40 view box. A flat series stays centred. The host supplies trusted image URLs and alternative text. Angular escapes text. Only named tones can be requested.

Keep the editor instance while ID and kind match so a telemetry update preserves the draft. Key the subtree by session to discard child control state on replacement. A save captures the session, disables concurrent actions and awaits the host. A rejection leaves confirmed values intact and permits retry. Completion only updates the captured session. The host reconciles by ID even when the operator has moved on. Use a manual Switch and restore Select to the confirmed binding until a new snapshot arrives.

## Requirements

[L2-221](../../../specs/L2.md#l2-221-selection-inspector) AC1 covers rendering, AC2–3 cover edits and AC4 covers isolation and keyboard use. Follow [L2-055](../../../specs/L2.md#l2-055-responsive-layouts) and [L2-056](../../../specs/L2.md#l2-056-accessibility). Stack controls, wrap rows and inherit focus and motion tokens.

## Diagrams

![context](diagrams/context.png)

![container](diagrams/container.png)

![component](diagrams/component.png)

![classes](diagrams/classes.png)

![save](diagrams/save.png)

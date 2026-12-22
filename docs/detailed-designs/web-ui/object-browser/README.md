# Folder browsing and object previews

## Overview

[ObjectBrowser](../../../design-system/components/object-browser.html) sits beside ObjectTree in a consuming workspace. The caller supplies paths, presentation, authorized folder reads and trusted view classes. The library has no route, persistence or network client.

## Description

Use an Angular resource keyed by immutable path. Pass its abort signal through to the loader. Only the active request can publish children. Render status, retry or the collection in mutually exclusive blocks. Track siblings by ID. A folder requests the extended path. A leaf selects its ID and opens Dialog. Keep the selected ID outside the presentation branches and clear it with the path. No change to the path or presentation occurs until the caller applies an event.

Resolve each leaf type by exact Map lookup. Pass the object through NgComponentOutlet to the registered component or interpolate plain text into Fact pairs. Never interpret a type string as markup. Conditional rendering destroys the outlet on close, navigation or teardown. Keep Dialog mounted for its focus restoration.

## Requirements

[L2-218](../../../specs/L2.md#l2-218-folder-browsing-and-object-previews) refines L1-012 and L1-018. AC1 covers request lifetime, AC2 host control and AC3 preview disposal. AC4 applies [L2-055](../../../specs/L2.md#l2-055-responsive-layouts) and [L2-056](../../../specs/L2.md#l2-056-accessibility).

## Diagrams

![Context](diagrams/context.png)

![Container](diagrams/container.png)

![Component](diagrams/component.png)

![Classes](diagrams/classes.png)

![Load](diagrams/load.png)

![Preview](diagrams/preview.png)

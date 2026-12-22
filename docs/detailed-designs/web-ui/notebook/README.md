# Notebook capture

## Overview

A workspace supplies a versioned notebook, a clock and an optional reading. NotebookView manages navigation, drafts, confirmation and disclosure. The host owns storage and remote notifications.

## Description

Use globally unique section, page and entry IDs. Select the default page initially, then keep selection by ID across immutable replacements, falling back to the first surviving items. Confirm subtree removal and clear orphaned defaults. Search only the current page.

Stage one operation at a time. Copy primitive reading fields on attachment and display epoch milliseconds as UTC. Use text interpolation throughout. A missing value leaves its label and time readable. Expansion emits a copy for optional host inspection. There is no object lookup or HTML trust boundary.

Save a cloned document at revision + 1 with the previous revision as the compare-and-set condition. Reject concurrent writes at storage. Disable competing actions during writes. A failed write keeps the editor for retry. A newer host input replaces local state, invalidates pending completions and cancels stale commands. Keep unsaved text for copying when an edit conflicts, requiring cancellation before a new edit.

## Requirements

[L2-233](../../../specs/L2.md#l2-233-workspace-notebook), [responsive layout](../../../specs/L2.md#l2-055-responsive-layouts) and [accessibility](../../../specs/L2.md#l2-056-accessibility). See the [API and examples](../../../design-system/components/notebook-view.html).

## Diagrams

![Component boundaries](diagrams/components.png)

![Save and notification ordering](diagrams/save.png)

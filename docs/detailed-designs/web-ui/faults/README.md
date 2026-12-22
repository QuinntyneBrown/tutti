# Fault list and operational indicators — Detailed design

## Purpose

Implements [L2-234](../../../specs/L2.md#l2-234-live-fault-list-and-operational-indicators) for [Issue 234](../../../issues/234-cupola-operations.md) under Epic 212.

## Architecture

![Fault list overview](diagrams/faults.png)

- `FaultList` (`tutti-fault-list`): composes unchanged Tutti `Table` (for live fault rows) and `DescriptionList` / `Fact` (for the selected fault detail view). Supports filtering (`all`, `active`, `acknowledged`, `shelved`), keyboard/pointer selection, permission flags (`canAcknowledge`, `canShelve`), duplicate-submission prevention while `pendingFaultIds` contains a fault ID, and per-fault rejected action error messages (`actionErrors`).
- Operational indicators composition: hosts compose existing unchanged `StatusStrip` (endpoint health, per-item save failures, frame rate), `Select` (operator status), `TextField` + `Button` (poll question), and `Banner` (dismissible notices). Cupola's `fault-inspector`, `notification-area`, `operator-status-indicator` and `poll-question` remain skipped per Epic 212 rules.

The fault name is a native button that remains available when permission to act is restricted. Enter and Space activate the same row selection as a pointer click. Acknowledge and Shelve stop the click before it reaches the row.

## Verification

- Acceptance test: `frontend/projects/tutti/src/app/faults.spec.ts` exercises `FaultList` alongside unchanged `StatusStrip`, `Select`, `TextField`, `Button` and `Banner` through `@tutti/components`, verifying permissions, pending duplicate-submission suppression, accepted and rejected acknowledge/shelve actions, and operational indicator display.

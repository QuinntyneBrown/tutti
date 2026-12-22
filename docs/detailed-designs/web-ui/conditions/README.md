# Conditions, filters and summary widgets — Detailed design

## Purpose

Implements [L2-227](../../../specs/L2.md#l2-227-conditions-filters-and-summary-widgets) for [Issue 227](../../../issues/227-cupola-conditions.md) under Epic 212.

## Architecture

![Conditions component overview](diagrams/conditions.png)

A pure evaluation module (`conditions-model.ts`) owns condition-set matching, derived calculations and filter rule evaluation so every visual component stays deterministic and host-driven:

- `ConditionSetView` (`tutti-condition-set-view`): edits conditions, criteria, triggers (`any`, `all`, `not`), outputs, tones and default fallback, plus an isolated test-data toggle and input map that never mutates live readings.
- `DerivedView` (`tutti-derived-view`): evaluates arithmetic formulas (`add`, `subtract`, `multiply`, `divide`, `avg`, `min`, `max`) or a condition set output against active (live or test) readings, displaying `—` and "Missing input" whenever required inputs are absent or non-finite.
- `FilterInspectorView` (`tutti-filter-inspector-view`): edits filter scope (`all` or `per-source`) and filter rules (`equals`, `contains`, `gt`, `gte`, `lt`, `lte`, `between`, `in-set`) with enable toggles, add/remove controls and live matched/excluded counts.
- `SummaryWidgetView` (`tutti-summary-widget-view`): renders the active rule's label, output, tone badge and live vs test-data status.
- `ConditionWidgetView` (`tutti-condition-widget-view`): renders a condition-driven status tile with semantic tone, explicit text state, optional click action emission and clean fallback when a condition is removed or inputs are missing.

## Verification

- Acceptance test: `frontend/projects/tutti/src/app/conditions.spec.ts` exercises all five components and pure helpers through `@tutti/components`, verifying criterion edits propagating to widget/summary/derived/filter outputs, condition removal, missing inputs, and test-data mode leaving live readings intact.

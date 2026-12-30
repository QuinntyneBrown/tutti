# Support policy and repository cleanup

## Overview

Tutti records its supported runtimes, operating systems, browsers, coding-agent CLIs, and peer protocol compatibility window in [`.agents/support-policy.yaml`](../../../../.agents/support-policy.yaml). The policy gives contributors and the [code cleanup workflow](../../../workflows/code-cleanup.workflow.json) (L2-342) an explicit baseline before proposing removals.

## Description

**Policy file.** `.agents/support-policy.yaml` follows the `code-cleanup` schema (`version: 1`, `staleness_days`, `platforms`, `protected_paths`). Each platform entry specifies `name`, `minimum`, and `reason`. Changes to the policy require owner approval.

**Protected paths.** Specification history (`docs/specs/`), issue history (`docs/issues/`), architecture decisions (`docs/adr/`), ordered SQLite migrations (`backend/src/Tutti.Node/Storage/NodeDatabase.cs`), and `.agents/support-policy.yaml` itself are protected and never proposed for automatic removal.

**Inline markers.**
- `@remove-when <condition>` marks backward-compatibility code that stays while the condition holds (for example, older peers in the factory, legacy wire fields, or older saved JSON shapes).
- `@stable <reason>` marks code that must remain untouched even when old or infrequently changed.

**Owner-approved cleanup.** The cleanup workflow audits against `.agents/support-policy.yaml`, produces candidate removals for owner selection, runs review-only checks (L2-338) and command checks (L2-339), and publishes a report. Nothing is deleted and no monthly schedule (L2-341) is created without explicit owner approval.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-344](../../../specs/L2.md#l2-344-clean-up-tutti-with-its-own-workflow) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Tutti maintains an owner-approved support policy, `@remove-when` compatibility markers, and owner-selected cleanup runs using L2-342. |

## Diagrams

![Support policy cleanup audit](diagrams/cleanup-audit.png)

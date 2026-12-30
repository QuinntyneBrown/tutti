# ADR-0004 — Continue useful work through recoverable failures

**Status:** Accepted
**Date:** 2026-12-30

## Context

Of 43 failed workflows, 31 reported blockers. Seven failures occurred during diagnosis itself. A missing screenshot, unavailable test database or absent log often affected one conclusion while other work remained possible. Some prompts required immediate failure for any missing evidence.

## Decision

Scope a gap to the work that depends on it. Try an authorized alternative, repair the cause where possible and keep working on independent outcomes. Provide the next attempt with redacted evidence. Check the remote revision and prior effects before repeating an operation. Apply [authorized delivery](0003-authorized-delivery.md) to each tested increment.

A diagnostic task can succeed by documenting reproducible findings, unknowns and next actions. A verification task cannot certify missing evidence. Preserve the requested acceptance criteria and report incomplete required work accurately after pursuing feasible alternatives.

## Consequences

Guidance changes what agents do within an attempt. It creates no scheduling gates, changes no retry budgets and grants no additional access. A failed file transfer before agent launch still needs transport recovery. Existing runs retain their saved definitions.

[Issue 486](../../issues/486-continue-recoverable-work.md)

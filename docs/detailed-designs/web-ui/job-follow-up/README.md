# Create a follow-up

## Overview

Owners can create a job from the current job page and choose which outcome releases it.

## Description

Job detail opens a prompt form with the source identity and outcome. Submit a single dependency with the selected condition. JobDraft persists it in the creation event. DependencyOutcome resolves on ledger replay and live changes. Queue a match, cancel a mismatch or cancellation, and wait through retries. Ordinary dependencies retain success semantics.

The owner sends POST /api/jobs with one ID in `dependsOn` and a lower-case `dependencyTrigger` of `success`, `failure` or `either`. The default choice is either. Deduplication includes both fields. A success job and a failure job on the same source have distinct identities even when their prompts match. Each evaluates the same final result independently. A separate draft store on JobDetail protects unfinished New job text. The worker identifies the actual outcome in its preamble. Upgrade all participating peers together because older nodes only understand success dependencies.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-255 | L1-006 | Owners can create a job from the current job page and choose which outcome releases it. |

## Diagrams

The owner controls the launch in Tutti.

![context](diagrams/context.png)

The editor submits to the local node.

![container](diagrams/container.png)

The editor builds a request for the node.

![component](diagrams/component.png)

The editor owns transient input.

![classes](diagrams/classes.png)

Create a follow-up.

![launch](diagrams/launch.png)

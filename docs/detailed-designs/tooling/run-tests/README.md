## Overview

The root test runner coordinates local checks before publication. Two acceptance tests simulate competing workers and secret rotation. They remain available for manual diagnosis of intermittent timing failures.

## Description

The Node entry point passes a fixed list of fully qualified method names to dotnet as one argument. Integration uses two inequalities joined by AND. The manual command uses equality joined by OR and targets the acceptance project. Both modes propagate a failed child process to the caller.

The default command selects a fixed set of files and .NET classes. The baseline counts passing cases, including each data row, and omits skipped cases. At 803b878 the Mac ran 124 tooling, 37 unit, 790 acceptance, 3 benchmark, 718 Angular and 184 browser cases. The nearest fifth of 1,856 is 371. A full run uses discovery so new files remain included. Suite names select individual integration checks. Unknown selections fail.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-252 | L1-019 | The integration runner shall exclude only the two intermittent claim and rotation methods, identify both exclusions and run the pair on request. |
| L2-253 | L1-019 | The pre-push runner shall execute one fifth of the baseline cases in under 120 seconds on lower-powered machines and preserve the full suite on demand. |

## Diagrams

The developer requests checks before publishing.

![context](diagrams/context.png)

Node starts the .NET test host.

![container](diagrams/container.png)

The runner builds the filter before starting a child process.

![component](diagrams/component.png)

Each suite describes a command and its working directory.

![structure](diagrams/structure.png)

Integration reports the exclusions.

![integration](diagrams/integration.png)

The diagnostic runs just the two methods.

![manual](diagrams/manual.png)
The default command runs the selected cases once.

![pre-push](diagrams/pre-push.png)

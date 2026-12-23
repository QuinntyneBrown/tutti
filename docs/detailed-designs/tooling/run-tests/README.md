## Overview

The root test runner coordinates local checks before publication. Two acceptance tests simulate competing workers and secret rotation. They remain available for manual diagnosis of intermittent timing failures.

## Description

The Node entry point passes a fixed list of fully qualified method names to dotnet as one argument. Integration uses two inequalities joined by AND. The manual command uses equality joined by OR and targets the acceptance project. Both modes propagate a failed child process to the caller.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-252 | L1-019 | The integration runner shall exclude only the two intermittent claim and rotation methods, identify both exclusions and run the pair on request. |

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

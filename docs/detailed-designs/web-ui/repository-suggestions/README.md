# GitHub repository suggestions

## Overview

New job and workflow cards share a repository combobox. Settings saves the GitHub username in browser storage after a successful save. The initial owner is QuinntyneBrown.

## Description

On focus, RepositoryPicker requests the first page through GitHubRepositories. The owner session endpoint runs the node's signed-in GitHub CLI with separate arguments. A fixed GraphQL query asks github.com for 100 owned names and a continuation cursor. The node validates the login and returns only matching names and the next cursor. Tokens, diagnostics and private names stay out of browser storage.

The browser loads subsequent pages sequentially, filters accumulated rows locally and shares a short-lived in-memory list. Changing owner cancels the old lookup. A failed request allows retry on focus. Selecting a row emits an HTTPS clone URL through the existing draft binding. Raw input still passes through each editor’s normal validation.

## Requirements

[L1-006](../../../specs/L1.md#l1-006-job-submission-from-the-ui) and [L2-256](../../../specs/L2.md#l2-256-github-repository-suggestions).

## Diagrams

![context](diagrams/context.png)

![container](diagrams/container.png)

![component](diagrams/component.png)

![classes](diagrams/classes.png)

![lookup](diagrams/lookup.png)

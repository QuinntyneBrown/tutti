# Read job prompts

## Overview

The inspector shows a human explanation alongside the selected job. The reader opens the same text and the entire original prompt in a modal that fills the viewport.

## Description

PromptReader takes the title and prompt. Its native dialog returns focus on close. Prompt changes invalidate the previous explanation. An owner-only endpoint looks up a local plain text file by the SHA-256 digest of the exact UTF-8 prompt. Local descriptions live under prompt-explanations in the node data folder. They never enter workflow definitions, job drafts, templates or agent inputs.

For new text and unavailable files the client derives a 50-word reading locally. Only complete 50-word descriptions can replace it. The inspector and standalone job view use the same component. Local backfill reads saved definitions without rewriting history.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-349 | L1-026 | Tutti shall show a full screen prompt and automatically supply a separate 50-word job explanation. |

## Diagrams

Owners read jobs in Tutti.

![context](diagrams/context.png)

The browser requests a local description by digest.

![container](diagrams/container.png)

The inspector supplies a single selected prompt.

![component](diagrams/component.png)

The reader owns the presentation state.

![class](diagrams/class.png)

The dialog keeps the selection intact.

![read](diagrams/read.png)

Only an exact match replaces the local text.

![explain](diagrams/explain.png)

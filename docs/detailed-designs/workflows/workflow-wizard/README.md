# Guide a workflow run

## Overview

A workflow template contains prompts for connected steps. A parameter is an input shared by the workflow or local to one step. A binding provides its value for one launch.

The wizard collects the same bindings as the [standard form](../workflow-parameters/README.md). It shows one question at a time. Authors can explain the purpose of each input and put related questions together. The browser can explain a question or offer an answer on the local device. The owner reviews the results before starting work.

## Description

**Configuration.** `WorkflowPage` opens `WorkflowWizardConfig` above the graph. The configuration includes all definitions, even on steps excluded from this run. The dialog edits a private list. Moving an item changes only its wizard position. Apply attaches the settings to the corresponding parameters in the draft. Cancel discards the list. A rename keeps the settings and deletion removes them.

An optional `wizard` object on `WorkflowParameter` carries the following fields. Text limits count UTF-16 units. Blank settings fall back to generated wording or omit the extra help.

| Field | Limit | Purpose |
| --- | --- | --- |
| `order` | Positive 32-bit integer | Earlier questions have lower values. Ties follow definition order. Unnumbered questions come last. |
| `question` | 200 | Replaces the question derived from the parameter name. |
| `hint` | 500 | Provides instructions that remain visible. |
| `tooltip` | 500 | Supplies additional context on hover, focus or tap. |
| `example` | 1,000 | Shows a sample that the owner can insert. |

**Storage.** `WorkflowParameters` validates settings while it checks defaults, before template writes, file exchange, scheduling or dispatch. The owner API retains its 1 MiB limit. The existing definition JSON carries settings in SQLite and version 1 files. Definitions without settings keep their existing representation. Older nodes with strict schemas can only open files without the extension. Resolved cards omit all parameter definitions. Use as draft restores the reusable source.

**Questions.** `wizardQuestions` pairs each definition with its scope, preserves its original position and sorts by wizard order. The run list uses the selected graph. Shared inputs come first by default, followed by each selected card's inputs. `WorkflowWizard` copies defaults into local answers on each opening. Back, All questions and Edit move through that copy. A text area accepts multiple lines. `WorkflowTextEditor` handles longer edits on a private copy. Closing the editor returns focus to its trigger. Dismissing the wizard restores focus to the launch control.

**Help.** The question shows a bounded excerpt around the first matching reference in each selected prompt. The assistant treats those excerpts, settings, answers and the previous exchange as data. It bounds the context and sends it only to the browser Prompt API. Explanations and follow-ups return text. Suggest answer requests a single editable value. Only Use suggestion applies it. The assistant never invokes a tool or interprets markup.

`WorkflowWizardAssistant` uses `NanoDraft` to start a fresh browser session after a user action. A download requires an explicit choice. Editing an answer, leaving the question, closing the dialog, stopping or reaching the time limit invalidates the operation. The session is destroyed on completion or cancellation. A late result cannot replace an answer. The owner can type, use an example and continue even if the model is absent. Assistant exchanges stay in memory for the active question.

**Insertion.** The wizard keeps one previous value in memory for Undo when inserting a suggestion or example. The owner can restore a blank or multiline value. Editing, navigating or cancelling clears that copy. Explanations and questions never replace an answer.

**Review and launch.** Each row includes the scope, question, answer and an Edit action. Review checks for blank and oversized answers and computes the same single-pass prompt expansion as the form. Expansion errors block confirmation. `WorkflowPage.submit` receives the original ordering of bindings and the resolved prompts for automatic metadata. The owner explicitly confirms a run or schedule. The node independently validates the graph, settings and bindings. A failed submission retains answers. An unchanged run retry reuses the pending request ID. Editing the workflow invalidates the pending request. A successful launch uses the existing confirmation and navigation.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| `L2-259` | `L1-026` | An owner can guide people through a complex template and get help from the browser at each question. |
| `L2-094` | `L1-026` | The owner shall be able to give a workflow template and each of its jobs zero or more named text parameters and supply values before running it. |
| `L2-095` | `L1-026` | The owner shall be able to edit long run values in Monaco and request a draft from Gemini Nano using the browser Prompt API. |
| `L2-254` | `L1-026` | Owners can disable steps for one launch without changing a saved workflow. |

## Diagrams

The owner authors and runs a template. Browser assistance remains optional.

![Workflow wizard context](diagrams/c4-context.png)

The browser keeps the conversation local. The node stores definitions and launches work.

![Containers and storage](diagrams/c4-container.png)

The wizard and standard form share the prompt resolver and submission path.

![Workflow components](diagrams/c4-component.png)

The parameter owns reusable guidance. Each binding belongs to a launch.

![Parameter, question and binding types](diagrams/class.png)

Applying settings updates the draft. Saving uses the existing template revision.

![Configure and save questions](diagrams/sequence-configure.png)

The assistant releases the browser session on success, failure and cancellation.

![Ask or suggest on device](diagrams/sequence-help.png)

The wizard checks the answers before sending the same request as the standard form.

![Review and submit](diagrams/sequence-run.png)

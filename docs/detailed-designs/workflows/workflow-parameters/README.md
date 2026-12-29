# Parameterize workflow templates and jobs

## Overview

Each workflow and each card may define named inputs. Definitions belong to the editable graph. A value belongs to one launch, including its later loop iterations. One shared value can appear in several prompts. Different cards can use the same local name independently.

## Description

**Authoring.** WorkflowParametersEditor edits names and optional defaults in two places. WorkflowPage owns shared definitions above the canvas and each WorkflowCard owns its own definitions. The editor offers insert buttons below the selected prompt. A button replaces the selection or inserts at the cursor and returns focus to the prompt. A shared reference looks like `{{project}}`. A local reference looks like `{{job.format}}`. Both forms are case-sensitive. A parameter name starts with an ASCII letter or underscore and has up to 64 letters, digits, underscores or hyphens. Names must be unique within one scope. On leaving the name field, a rename between two valid unique names updates only the references owned by that definition. A shared rename applies to every prompt. A local rename applies to the selected job. Ambiguous names stay visible for correction.

**Storage.** The existing template endpoints persist the raw prompts alongside optional `parameters` arrays in WorkflowDefinition and WorkflowCard. Each entry has a name and optional defaultValue. An optional integerRange declares a minimum and an optional inclusive maximum. The server checks integer defaults on save and checks every scoped binding before expansion, including nested launches and standalone job templates. An invalid range or input uses the existing validation error path. Parameters without a range stay free text. Saving checks the graph, names and references, even when there are no defaults. Template revisions still protect concurrent edits. The API accepts run values only on a new run. A nullable source column on workflow_runs holds the original parameterized definition for Use as draft. Old rows remain readable. Ordinary workflows keep their existing representation and launch behavior.

**Run dialog.** When the draft has any parameters, Run workflow opens WorkflowParameterDialog. The dialog collects shared values once, then groups job values by card ID. It preloads defaults and marks blank values when the owner tries to start. The preview shows all job prompts. Empty inputs leave their references visible until filled. Cancel, close and Escape dismiss the dialog without submitting. Focus returns to the run button. The existing Tutti dialog keeps the footer visible on phones. A failed request retains the editor, inputs and retry ID. Editing a value invalidates the previous submission.

**Substitution.** The browser resolves a preview using only the selected scope and passes resolved prompts to JobMetadataGenerator. Manual titles still take precedence. The owner POST to `/api/workflows` sends the original definition with the chosen metadata and a separate values array of name, value and optional cardId. The server independently checks the declarations, bindings, references and final prompt lengths. An omitted binding may use its saved default. An explicit value must contain non-whitespace text. Match each reference once in the source, copying the inserted text verbatim. No formula, shell or recursive expansion is involved. With zero declarations all text stays literal. Values are ordinary job content and may be visible on peers. They are unsuitable for secrets.

**Execution.** WorkflowService validates the complete request before writing any ledger events. It records the resolved definition, the reusable source, the job events and any loop or task generator registrations in the original transaction. The node compares the resolved graph and its source on a retry. Changing inputs that affect a prompt requires a fresh run ID. Repeats use the original resolved graph. Run pages show resolved prompts and Use as draft restores the original names, placeholders and defaults. Template updates and deletion leave earlier runs intact. Existing membership, session, mutation and request size checks apply.

**Long inputs.** WorkflowParameterDialog keeps the launch values while WorkflowTextEditor edits a private copy in a large dialog while the launch dialog is hidden. Opening this view loads Monaco from local assets and expands the panel. The frontend install bundles the pinned Monaco core and worker separately. The editor uses the shell style nonce for theme styles. The build script adapts the line renderer to set numeric layout properties through the DOM under the existing content security policy. Review these integration points on a Monaco upgrade and rerun the installed style policy test. Plain text remains editable if loading fails. A compact textarea preserves line breaks after Apply. Count UTF-16 units before applying. The assembled prompt still has its own size check.

**Drafting.** Check LanguageModel availability on opening. A direct user action starts a fresh on-device session, including any required download. Send the drafting instruction alone with a fixed system message. Lock editing during generation and make replacement undoable. Stop, cancellation and teardown abort the operation and release its session. Ignore results after cancellation. No draft, instruction or workflow request is persisted by this step. Applied values are ordinary job data and may be visible to peers after launch.

The esbuild loader in `frontend/scripts/build-monaco.mjs` matches the full `editor/browser/view/viewLayer.js` suffix with either Windows or Unix path separators. The same layout helper applies to both bundles. The installed style policy test checks the positions of consecutive rendered lines.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-094](../../../specs/L2.md#l2-094-workflow-parameters) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to give a workflow template and each of its jobs zero or more named text parameters and supply values before running it. |
| [L2-095](../../../specs/L2.md#l2-095-long-workflow-inputs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to edit long run values in Monaco and request a draft from Gemini Nano using the browser Prompt API. |

## Diagrams

The browser keeps edits separate until Apply. Starting the run remains a separate decision.

![Compose and apply a run value](diagrams/sequence-draft.png)

The factory owner decides which values to use for a run.

![Context](diagrams/c4-context.png)

The browser prepares a preview and the originating node validates the final submission.

![Containers](diagrams/c4-container.png)

Templates and runs share the same parameter validation.

![Components](diagrams/c4-component.png)

A binding identifies a name and optionally the card that owns it.

![Structure](diagrams/class.png)

Saving keeps placeholders and defaults even before any input values exist.

![Save](diagrams/sequence-save.png)

The owner can preview all jobs or cancel without starting work.

![Preview](diagrams/sequence-preview.png)

Each side resolves the original prompts. Only the server can queue jobs.

![Start](diagrams/sequence-start.png)

A loop reuses the resolved graph while a new draft starts with saved defaults.

![Repeat](diagrams/sequence-repeat.png)

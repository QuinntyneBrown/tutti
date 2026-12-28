# Job editor

## Overview

The full-page master-detail job editor (`/jobs/editor` and `/jobs/editor/:templateId`) gives owners a dedicated workspace to browse, filter, author, validate, save, delete, schedule, and run standalone jobs and reusable job templates using **Monaco Editor** beside a **CDK virtual-scrollable** template list. Every selected template and active filter/sort state lives in the URL for direct deep linking and reload safety.

## Description

**Entry points.** Clicking **New job** keeps opening `NewJobDialog` so quick one-click submission remains unchanged. A new optional `[tuttiDialogHeaderAction]` slot on `tutti-dialog` hosts an **Open full editor** button that closes the dialog while preserving `JobDraftStore` state and navigates to `/jobs/editor` (or `/jobs/editor/:templateId` when editing a saved template). Each row of `JobTemplatesDialog` also exposes an **Editor** action that deep-links directly to `/jobs/editor/:id`.

**Responsive master-detail layout.** On desktop viewports (`>= 992px`), `JobEditorPage` fills the viewport height (`100dvh`) with a resizable left master pane (`240px–440px`, default `320px`) separated by `tutti-splitter` from the scrollable detail editor pane. On narrow viewports (`320px–991px`), a segmented switcher toggles between `Templates (N)` and `Editor` with zero horizontal overflow.

**Virtualized, filterable master list (`JobTemplateList`).** Powered by existing `GET /api/jobs/templates` summaries and `job-template-filters.ts`, the master pane renders rows through `CdkVirtualScrollViewport` (`itemSize="68"`, `minBufferPx="400"`, `maxBufferPx="800"`, `trackBy`). It supports search (`q`), Parameters (`all | parameterized | plain`), Model tier (`all | default | frontier | deep-work | balanced | fast`), Scope (`all | shared | local`), and Sort (`title-asc | title-desc | params-desc`), all synced to URL query parameters. Keyboard users navigate with `ArrowUp`, `ArrowDown`, `Home`, and `End`. Deep-linking scrolls the selected item into view via `scrollToIndex()`.

**Monaco editor (`JobMonacoEditor`).** Shares the existing CSP-safe dynamic loader (`workflow-text-editor/monaco.ts`) via a new `loadMonacoApi()` helper that returns `{ editor, languages }` without affecting the 300 KB initial bundle budget. It registers two lightweight Monarch languages:
- `tutti-prompt` — highlights `{{name}}` parameter tokens with cursor-accurate `insertAtCursor()` insertion chips.
- `tutti-json` — highlights raw `JobTemplateDefinition` JSON when toggled into **JSON** mode, with live parsing, field validation, and **Revert JSON** recovery.

The editor syncs live with `ThemeService` (`vs` / `vs-dark`), keeps `tabFocusMode: true` for keyboard accessibility, and falls back gracefully to `<tutti-textarea>` if Monaco fails to load.

**Shared authoring & submission.** The detail pane reuses `WorkflowParametersEditor`, `WorkflowWizardConfig`, `WorkflowParameterDialog` (`kind="job"`), `WorkflowWizard` (`kind="job"`), `ScheduleFields`, `NanoDraft`, `JobTemplateFiles`, `JobMetadataGenerator`, and `JobDraftStore`. Dirty edits prompt before switching templates or navigating back to `/jobs`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-319](../../../specs/L2.md#l2-319-full-page-master-detail-job-editor) | [L1-006](../../../specs/L1.md#l1-006-job-submission-from-the-ui), [L1-028](../../../specs/L1.md#l1-028-scheduled-work) | Full-page, deep-linkable master-detail job editor with Monaco (`Prompt`/`JSON`) and virtualized template list. |

## Architecture

```mermaid
flowchart LR
    TopBar["TopBar: New job"] --> NJD["NewJobDialog\n(Open full editor)"]
    NJD -->|"preserves JobDraftStore"| JEP["JobEditorPage\n/jobs/editor[/:templateId]"]
    JTD["JobTemplatesDialog\n(Editor)"] --> JEP
    URL["Direct link / reload\n?q=&params=&tier=&scope=&sort="] --> JEP

    subgraph JEP["JobEditorPage (lazy route)"]
        direction LR
        Master["JobTemplateList\nCdkVirtualScrollViewport\nSearch + Filters + Sort"]
        Split["tutti-splitter\n(>= 992px)"]
        Detail["Detail Pane\nJobMonacoEditor (tutti-prompt / tutti-json)\nParameters + Wizard + Schedule + Options"]
        Master --- Split --- Detail
    end

    Master --> JT["GET /api/jobs/templates"]
    Detail --> JT1["GET / POST / DELETE /api/jobs/templates/:id"]
    Detail --> Run["POST /api/jobs | /api/jobs/templated | /api/schedules"]
```

## Deep-link & dirty-guard sequence

```mermaid
sequenceDiagram
    actor Owner
    participant Router as Angular Router
    participant Page as JobEditorPage
    participant API as /api/jobs/templates

    Owner->>Router: Open /jobs/editor/tpl-1?tier=frontier&params=parameterized
    Router->>Page: paramMap(templateId=tpl-1) + queryParamMap
    Page->>Page: Restore filter state from queryParamMap
    Page->>API: GET /api/jobs/templates
    Page->>API: GET /api/jobs/templates/tpl-1
    API-->>Page: Template summaries + definition
    Page->>Page: Load draft + clean baseline; scrollToIndex(tpl-1)

    Owner->>Page: Edit prompt in Monaco (dirty = true)
    Owner->>Page: Click tpl-2 in master list
    Page->>Owner: Confirm "Discard unsaved changes?"
    alt Keep editing
        Owner-->>Page: Stay on tpl-1 with edits intact
    else Discard changes
        Owner->>Router: Navigate /jobs/editor/tpl-2 (preserving filters)
        Router->>Page: Load tpl-2 into editor context
    end
```

## Editor mode state

```mermaid
stateDiagram-v2
    [*] --> PromptMode
    PromptMode --> JsonMode: Toggle "JSON"\n(serialize JobTemplateDefinition)
    JsonMode --> JsonMode: Valid edit\n(sync back to draft)
    JsonMode --> JsonInvalid: Syntax or schema error\n(block Save / Run / switch)
    JsonInvalid --> JsonMode: Fix JSON or click "Revert JSON"
    JsonMode --> PromptMode: Toggle "Prompt" (when valid)
```

## Vertical slices

1. **Routes & entry points** — `[tuttiDialogHeaderAction]` slot on `tutti-dialog`, lazy `/jobs/editor` & `/jobs/editor/:templateId` routes registered before `jobs/:id`, **Open full editor** in `NewJobDialog`, **Editor** action in `JobTemplatesDialog`.
2. **Monaco loader & `JobMonacoEditor`** — `loadMonacoApi()` with `tutti-prompt` and `tutti-json` Monarch tokenizers, theme sync, `insertAtCursor()`, and textarea fallback.
3. **Filters & `JobTemplateList`** — Pure filter/sort/URL helpers (`job-template-filters.ts`) and CDK virtual scroll master list (`job-template-list`) with keyboard nav and full state coverage.
4. **`JobEditorPage`** — Full-page responsive master-detail shell, deep linking, dirty guard, Prompt/JSON mode sync, save/update/409/delete, download, schedule, and run/wizard flows.
5. **Playwright E2E & axe audit** — Page Object Model (`e2e/pages/job-editor-page.ts`) and `e2e/job-editor.spec.ts` covering draft handoff, 250+ template virtualization, deep-link reload, Prompt ↔ JSON round-trip, and 320/1280 light/dark accessibility.

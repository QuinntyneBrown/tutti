# New job dialog

## Overview

**New job** opens from the top bar or the empty job list. Prompt is the only field shown by default. Settings controls whether the user supplies a title. More options reveals the remaining fields. A successful submission closes the dialog and confirms with a link to the job.

- **draft** — the dialog's unsaved values, kept in `JobDraftStore` so closing and reopening keeps them
- **deduplicated** — the API found the same active job and returned it instead of queuing another (L2-021)

## Description

- **`NewJobDialog`** (`src/app/jobs/new-job-dialog/`) — renders `.backdrop` and `.dialog` with `role=dialog`, `aria-modal`, a focus trap (`cdkTrapFocus`) and first focus on the manual title when enabled or otherwise the prompt. Escape, the backdrop, the close button and Cancel emit `closed` unless a request is in flight.
- **Checking (AC2)** — on **Queue job** an empty manual title or empty prompt sets an inline `.field__error`, `aria-invalid` and a `.form-summary` alert ("Fix 2 things before queuing"), moves focus to the first bad field and sends nothing.
- **Sending (AC1)** — the button turns busy (`aria-busy`, disabled, spinner, "Queuing…") and the fields go read-only while `POST /api/jobs` runs. The body has `title`, `prompt`, `priority`, `repository` `{url, ref}` only when a URL is given, `requiredCapabilities`, `maxAttempts` and `pushBranch`. On `202` the draft is reset, the dialog closes and `Toasts` shows "Job queued" or "Already queued - showing existing job" with **View job** linking to `?job=<id>` (the detail drawer opens from it in slice 026).
- **Server errors (AC3)** — a `400` problem's `errors` keys are mapped to fields by `fieldOf`: `repository.url` to the repository address, `repository.ref` to the ref, `requiredCapabilities[n]` to the tag input, and so on; errors for inferred title appear at Prompt, and the summary counts invalid fields. Any other failure shows "Couldn't queue the job" and keeps the draft.
- **`Toasts` and `ToastRegion`** (`src/app/core/toasts.ts`, `src/app/shell/toast-region/`) — a polite live region at the bottom; at most three toasts, each dismissed after five seconds or by its close button.
- **`App`** — opens the dialog from the top bar and the job list's empty state, loads it lazily with `@defer` (its own 7 KB chunk, L2-052), marks the page `inert` while open and returns focus to the opener on close.

### Model tier (L2-312 AC5)

A top-level **Model tier** `tutti-segmented-control` (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`) appears directly below Prompt — never hidden behind **More options**. The selection lives in `JobDraftStore.modelTier` (`''` for Default) so closing and reopening preserves it and `reset()` clears it. Submitting (`POST /api/jobs`) or scheduling (`POST /api/schedules`) includes `modelTier` only when a tier is chosen and omits it for `Default`. Selecting a tier checks online computers' capabilities (`agent:<name>:tier:<tier>` if an `agent:` capability is typed, otherwise `tier:<tier>`, respecting **This computer only**) and shows a plain inline warning when no eligible computer supports it. Opening **Create follow-up** pre-fills `modelTier` from the source job's `draft.modelTier`. A `400` error keyed on `modelTier` renders inline on the field.

### Optional fields (L2-037 AC8)

Each opening resets the More options disclosure to collapsed. Keep Prompt and any enabled manual fields outside it. The link-style button exposes aria-expanded. Priority, repository, ref, capabilities, dependencies, attempts and push branch live in the draft store independently of their controls. Keep the existing UI defaults, including normal priority, three attempts and push enabled. Expand before focusing an invalid optional control on a 400 response. Clear stale errors on close.

### Automatic title (L2-037 AC5–7)

JobMetadataGenerator shares two browser preferences with Settings. Neither is enabled by default. Show manual fields independently and keep unsent values in JobDraftStore. When either field is automatic, show one Prompt API status and offer setup if the browser can download its model. With both manual, skip all model checks.

On Queue job, validate visible inputs and lock the draft. Use one on-device [Prompt API](https://developer.chrome.com/docs/ai/prompt-api) session with a JSON schema restricted to automatic fields. Supply at most 2,000 characters of the task as data. Accept a short nonempty title. Ignore unwanted keys. Abort inference after five seconds and release the session.

On unsupported devices, during download, on failure or for invalid individual fields, derive the missing title from a bounded excerpt Preserve manual values. POST once with the unchanged prompt and valid title. Show the actual source in the confirmation. Surface validation errors for hidden fields at Prompt.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-037`](../../../../docs/specs/L2.md#l2-037-new-job-dialog) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | **New job** shows Prompt and any enabled manual fields. **More options** reveals repository URL and ref, required capabilities (tag input with suggestions taken from peer capabilities), priority, dependencies (searchable job picker), max attempts and push branch. Validation matches L2-020. Submitting shows a busy state and closes the dialog on `202`. |
| [`L2-312`](../../../../docs/specs/L2.md#l2-312-select-a-model-tier-on-a-job) | [`L1-006`](../../../../docs/specs/L1.md#l1-006-job-submission-and-lifecycle) | AC5. Top-level **Model tier** selector (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`) in New job and Create follow-up, sending `modelTier` when chosen, warning when no eligible computer supports it, and showing server validation errors inline. |

## Diagrams

### System context

The person queues a job on the factory from the browser.

![System context — New job dialog](diagrams/c4-context.png)

### Containers

The dialog is a lazy chunk of the Angular app.

![Containers — New job dialog](diagrams/c4-container.png)

### Components

The draft outlives the dialog; the toast outlives the dialog too.

![Components — New job dialog](diagrams/c4-component.png)

### Classes

Errors are one map from field to message, from either side.

![Classes — New job dialog](diagrams/class.png)

### Queue job

A 400 keeps the dialog open with field errors; a 202 closes it with a toast.

![Queue job — New job dialog](diagrams/sequence.png)

## Notes

- The capability warning (AC4) is in [Capability matching and eligibility](../../scheduling/eligibility/README.md); the dependency picker comes with slice 060.
- Magic Patterns shows priority and attempts as segmented controls; the older mocks used selects, and were updated.
- **Cut-over to `@tutti/components` (major-fixes).** The dialog is `tutti-dialog` with `tutti-form-field`, `tutti-segmented-control`, `tutti-text-field`, `tutti-textarea`, `tutti-tag-input` and `tutti-switch`, mounted once in the shell with `@defer (when NewJobDialogState.opened())` and opened from the header and the empty Jobs panel. The error summary is a `tutti-inline-message` ("2 fields need attention before the job can be queued."), the service failure reads "The job wasn't queued." (MP copy), and focus moves to the first `aria-invalid` control. `Toasts` and `ToastRegion` are replaced by the library `ToastService` and `tutti-toast-region`; **View job** navigates to `/jobs/<id>`.

# New job dialog

## Overview

New job, in the top bar or the empty job list, opens a dialog to queue a job on the factory. It follows the Magic Patterns NewJobDialog: segmented kind, priority and attempts, title, prompt with a character count, repository address and ref, a capability tag input and a push-branch switch. Title and prompt are checked before sending; the API's own field errors land next to their fields; success closes the dialog and confirms with a toast linking to the job.

- **draft** — the dialog's unsaved values, kept in `JobDraftStore` so closing and reopening keeps them
- **deduplicated** — the API found the same active job and returned it instead of queuing another (L2-021)

## Description

- **`NewJobDialog`** (`src/app/jobs/new-job-dialog/`) — renders `.backdrop` and `.dialog` with `role=dialog`, `aria-modal`, a focus trap (`cdkTrapFocus`) and first focus on the title or, in automatic mode, the prompt. Escape, the backdrop, the close button and Cancel emit `closed` unless a request is in flight.
- **Checking (AC2)** — on **Queue job** an empty manual title or empty prompt sets an inline `.field__error`, `aria-invalid` and a `.form-summary` alert ("Fix 2 things before queuing"), moves focus to the first bad field and sends nothing.
- **Sending (AC1)** — the button turns busy (`aria-busy`, disabled, spinner, "Queuing…") and the fields go read-only while `POST /api/jobs` runs. The body has `kind`, `title`, `prompt`, `priority`, `repository` `{url, ref}` only when a URL is given, `requiredCapabilities`, `maxAttempts` and `pushBranch`. On `202` the draft is reset, the dialog closes and `Toasts` shows "Job queued" or "Already queued - showing existing job" with **View job** linking to `?job=<id>` (the detail drawer opens from it in slice 026).
- **Server errors (AC3)** — a `400` problem's `errors` keys are mapped to fields by `fieldOf`: `repository.url` to the repository address, `repository.ref` to the ref, `requiredCapabilities[n]` to the tag input, and so on; each shows next to its field and in the summary. Any other failure shows "Couldn't queue the job" and keeps the draft.
- **`Toasts` and `ToastRegion`** (`src/app/core/toasts.ts`, `src/app/shell/toast-region/`) — a polite live region at the bottom; at most three toasts, each dismissed after six seconds or by its close button.
- **`App`** — opens the dialog from the top bar and the job list's empty state, loads it lazily with `@defer` (its own 7 KB chunk, L2-052), marks the page `inert` while open and returns focus to the opener on close.

### Optional fields (L2-037 AC8)

Each opening resets the More options disclosure to collapsed. Keep Kind, Prompt and any required manual Title outside it. The link-style button exposes aria-expanded. Priority, repository, ref, capabilities, dependencies, attempts and push branch live in the draft store independently of their controls. Keep the existing UI defaults, including normal priority, three attempts and push enabled. Expand before focusing an invalid optional control on a 400 response. Clear stale errors on close.

### Automatic titles (L2-037 AC5–7)

The Settings drawer stores the manual/automatic preference in browser local storage after Save. Only an explicit true enables manual titles. New job reads the same service and shows automatic title status below Prompt. Blocked storage keeps the preference in memory. Hide Title in automatic mode and remove stale title errors. Preserve any typed title in the unsent draft for switching back.

Check the [Prompt API](https://developer.chrome.com/docs/ai/prompt-api) when automatic mode opens. Use the browser model (Gemini Nano in Chrome) when ready. Offer an explicit setup button for a downloadable model. Setup runs from a user gesture and never blocks submission. Show API availability in the setting row and announce changes.

After prompt validation, lock the form and take one snapshot. Ask for a short title using only a bounded prefix as data. Limit waiting to five seconds, abort outstanding inference and release the session. If unavailable, downloading, timed out, empty or failed, take a short local excerpt. Collapse whitespace and truncate without splitting a surrogate pair. Never call a separate network service for a title. The existing POST receives the title and the unchanged prompt. Show the actual source in the toast and retain the draft on errors.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-037`](../../../../docs/specs/L2.md#l2-037-new-job-dialog) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | **New job** opens a dialog with fields for kind, title, prompt, repository URL and ref, required capabilities (tag input with suggestions taken from peer capabilities), priority, dependencies (searchable job picker), max attempts and push branch. Validation matches L2-020. Submitting shows a busy state and closes the dialog on `202`. |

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
- Magic Patterns shows kind, priority and attempts as segmented controls; the older mocks used selects, and were updated.
- **Cut-over to `@tutti/components` (major-fixes).** The dialog is `tutti-dialog` with `tutti-form-field`, `tutti-segmented-control`, `tutti-text-field`, `tutti-textarea`, `tutti-tag-input` and `tutti-switch`, mounted once in the shell with `@defer (when NewJobDialogState.opened())` and opened from the header and the empty Jobs panel. The error summary is a `tutti-inline-message` ("2 fields need attention before the job can be queued."), the service failure reads "The job wasn't queued." (MP copy), and focus moves to the first `aria-invalid` control. `Toasts` and `ToastRegion` are replaced by the library `ToastService` and `tutti-toast-region`; **View job** navigates to `/jobs/<id>`.

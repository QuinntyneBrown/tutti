# Send Tutti-branded email

## Overview

An owner can ask Tutti to send an email when a [workflow pause](../pause-workflow/README.md) needs attention. The computer that started the workflow sends one message. An inbox can display either its HTML or its plain text. Both identify the run and the step. The owner opens the run, reads the private instructions and chooses **Continue** in Tutti.

![The delivered alert at a desktop width on Paper and a phone width on Night](preview.jpg)

## Description

**Delivery.** `WorkflowEmailDispatcher` claims a pending alert from `WorkflowNotifications`, reads the local account and confirms that the pause still needs attention. Each attempt, including a manual retry, calls `WorkflowEmail.Compose` with the account address, the notification and the local web port. The composer receives no password, prompt, job output or pause instructions. The dispatcher disposes the message and its streams after sending, including on failure or cancellation. The existing 20-second timeout covers the attempt.

**Content.** A `WorkflowNotification` contains the run ID, step ID and workflow title. The composer collapses line breaks in the title and encodes it for HTML text. The subject uses the step number. The inbox preview identifies the workflow. The only action points at `http://localhost:{port}/workflows/{runId}`. The link opens a page on the originating computer. The page reads the current state, which can change after the alert leaves Tutti. Only an explicit owner request continues a run.

**Presentation.** The [email pattern](../../../design-system/patterns/notifications.html#email) uses a dark masthead with the [Tutti lockup](../../../assets/tutti-logo-dark.svg) and a five-node pause dial. The body uses Paper or Night colors. A fluid table limits the width to 600 px. Essential colors, spacing, fonts and link styling appear inline. Style rules refine the phone and dark layouts. The HTML includes live status text, the owner action and a fallback path through Workflows. Decorative artwork has empty alternative text.

**Message format.** `MailMessage` holds a UTF-8 plain body and one UTF-8 HTML `AlternateView`. Each image has a unique content ID. An HTML `cid:` reference names the corresponding `LinkedResource`. The build embeds the [PNG lockup](../../../design-system/assets/email/tutti.png) and [JPEG illustration](../../../design-system/assets/email/workflow-pause.jpg) in the node assembly. The node needs no image server or design files at runtime.

**Transmission.** `WorkflowMailer` implements `IWorkflowMailer` with one authenticated SMTP submission over STARTTLS. The configured owner address receives the message and appears as its sender with the display name Tutti. The .NET serializer writes the two choices as `multipart/alternative` with the HTML and its resources grouped in `multipart/related`. The HTML budget is 32 KiB. The whole message, including encoded images, stays below 256 KiB. The existing delivery state records success or failure independently of the pause decision.

## Emails about a run

A failed or finished run used to send nothing ([L2-281](../../../specs/L2.md#l2-281-emails-about-a-run)).

- `WorkflowEvents.Find` works out what is true of a run now. It doesn't listen for changes, so nothing is missed while Tutti is stopped.
- A unique key stops duplicates: the failed job, the held task, the last sign of progress, or how often the run was resumed.
- `workflow_runs.reported` marks the runs to look at. They are read when a job changes, and every 30 seconds for what only depends on time.
- The last sign of progress is the newest start, end or agent activity of any job. Agent activity also arrives from other computers, with their heartbeats.
- The dispatcher sends pause emails first, then these. It never runs inside a workflow's transaction.
- The masthead and layout are shared with the pause email. The dial with the pause sign is left out.
- Causes and actions are fixed texts in Tutti. What an agent said stays on the run's page.

![Tell the owner about a run](diagrams/sequence-run-events.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-258](../../../specs/L2.md#l2-258-branded-email) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Tutti shall send a single, recognizable notification that owners can act on in an HTML or text inbox. This applies to every outgoing Tutti email, currently the workflow pause alert in [L2-257](../../../specs/L2.md#l2-257-workflow-pauses). |
| [L2-281](../../../specs/L2.md#l2-281-emails-about-a-run) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Finished, failed, held and stalled runs can send an email. |

## Diagrams

The mail provider delivers the alert. The owner makes the decision in Tutti.

![Owner and email provider](diagrams/c4-context.png)

The originating node holds the local run, reads the account and supplies both images.

![Tutti and the inbox](diagrams/c4-container.png)

The composer prepares content independently of SMTP credentials and delivery state.

![Composition and transport](diagrams/c4-component.png)

Each message owns its HTML view and the two image streams.

![Message and adapter types](diagrams/class.png)

An alert and a retry follow the same path from the queue to the inbox.

![Compose and deliver an alert](diagrams/sequence-send.png)

Either version returns the owner to the same run. Opening it reads the latest state.

![Open a workflow from email](diagrams/sequence-open.png)

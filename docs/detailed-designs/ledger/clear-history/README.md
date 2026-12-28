# Clear job history

## Overview

Owners can remove finished jobs from every paired computer. The cutoff is the time of confirmation in the ledger's hybrid clock. Each computer applies it locally, so private jobs stay private.

## Description

SettingsDrawer opens a small dialog with Cancel focused. It sends one owner-only DELETE to /api/node/job-history. Failure leaves the dialog open for retry. Success refreshes Jobs and explains that peers clear on sync.

LocalLedger records HistoryCleared. LedgerStore uses its existing writer transaction to delete terminal jobs through the cutoff, their events, snapshots, callback data, client keys, sign-in uses and artifact indexes. Preserve prerequisites for active work. Templates, schedules and workflow definitions are separate. Files outside SQLite are outside this action.

Keep public sequence positions as empty ranges so an offline peer can advance its digest without receiving job content. Range returns ErasedSequence for those positions. The latest cutoff also applies to late terminal projections. The factory leave path resets the ledger. All peers need a version that understands the new events.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| L2-310 | L1-017 | An owner shall be able to permanently clear finished jobs from the databases of all paired computers through Settings. |

## Diagrams

Owners initiate the clear and paired computers apply it.

![Context](diagrams/context.png)

Each node writes its own database.

![Container](diagrams/container.png)

Local requests and peer catch-up share the writer.

![Component](diagrams/component.png)

The cutoff and empty sequence positions carry no job content.

![Class](diagrams/class.png)

A cancellation ends locally. A committed clear travels even after a disconnect.

![Sequence](diagrams/sequence.png)

---
name: tutti-local
description: Use /tutti-local followed by a task to create and run a Tutti workflow only on this computer, with user-selected tiers, artifact handoffs, polling and recovery.
---

# Run Tutti on this computer

Take the text following `/tutti-local` as the task. Ask for the task if missing.

Follow [the shared workflow procedure](../tutti/workflow.md) with `MODE=local`, `localOnly: true` and [the runner](../tutti/scripts/run.py). Keep these settings through every repair and restart. The runner pins https://tutti.local to loopback and checks the returned workflow's placement. Tutti applies the workflow flag to all jobs. Do not dispatch work through other schedulers or remote workers.

If this node cannot run a required step, diagnose local availability and report any remaining blocker. Never switch to factory mode. Local placement controls where jobs execute. It does not make model calls or repository access offline.

---
name: tutti
description: Use /tutti followed by a task to design, create and run a native workflow at https://tutti.local with eligible factory workers, user-selectable tiers, artifact handoffs, polling and recovery. Use tutti-local for this computer only.
---

# Run a Tutti workflow

Take the text following `/tutti` as the task. Ask for the task if missing. For computer-only requests use [tutti-local](../tutti-local/SKILL.md).

Follow [the workflow procedure](workflow.md) with `MODE=factory` (neither `localOnly` nor `externalOnly`), `MODE=external` (`externalOnly: true` to exclude this computer), or `MODE=local` (`localOnly: true`), and [the runner](scripts/run.py). Explain that eligible computers in the factory can receive jobs and shared files.

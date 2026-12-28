# 348 — Epic: Model tiers for jobs and workflows

**Status:** Completed · **Type:** Epic · **Journey:** J07 · **Effort:** 8 days

## Goal

When creating a job or workflow, the user can select a model tier (**Frontier**, **Deep Work**, **Balanced**, or **Fast**) instead of hard-coding a provider-specific model name, and each AI provider's model for every tier is configurable per computer.

## Model tiers and built-in defaults

| # | Tier | Wire value | Claude (`claude`) | Codex (`codex`) | Antigravity (`agy`) | Copilot (`copilot`) & custom |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Frontier | `frontier` | Astra | Fable | Carbon | Unmapped until configured |
| 2 | Deep Work | `deep-work` | Opus | Sol | Neon | Unmapped until configured |
| 3 | Balanced | `balanced` | Sonnet | Terra | Helium | Unmapped until configured |
| 4 | Fast | `fast` | Haiku | Luna | Flash-Lite | Unmapped until configured |

When no tier is selected, jobs and workflows keep existing default-model behaviour so existing jobs, templates, clients, and mixed-version peers continue working unchanged.

## Slices, in suggested order

Every slice is scoped to **0.5 days** for one intermediate developer following the [definition of done](../definition-of-done.md).

### Foundation & provider configuration
- [x] [349 — Define model tiers and built-in provider defaults](349-model-tier-provider-defaults.md) — 0.5 days
- [x] [350 — Persist per-provider model tiers in Node Settings API](350-node-settings-model-tiers-api.md) — 0.5 days (depends on 349)

### Jobs backend & scheduling
- [x] [351 — Accept and store model tier on job drafts](351-job-draft-model-tier.md) — 0.5 days (depends on 349)
- [x] [352 — Advertise supported model tiers and match eligible computers](352-model-tier-capabilities-and-eligibility.md) — 0.5 days (depends on 350, 351)
- [x] [353 — Launch and resume agents with the tier's resolved model](353-worker-resolve-model-tier.md) — 0.5 days (depends on 350, 351, 352)

### Workflows backend
- [x] [354 — Support model tier on workflows, step cards and nested workflows](354-workflow-model-tier-planning.md) — 0.5 days (depends on 351, 352)
- [x] [355 — Preserve model tier across templates, files, schedules, tasks and recovery](355-workflow-model-tier-persistence.md) — 0.5 days (depends on 354)

### Client API & `tutti` CLI
- [x] [356 — Pass --tier on tutti submit and document job modelTier](356-cli-submit-model-tier.md) — 0.5 days (depends on 351)
- [x] [357 — Override model tier when starting a workflow via Client API and tutti start](357-client-and-cli-start-workflow-tier.md) — 0.5 days (depends on 354)

### Web UI (desktop & tablet)
- [x] [358 — Configure each provider's model tiers in Settings](358-settings-configure-provider-tiers.md) — 0.5 days (depends on 350)
- [x] [359 — Select model tier in the New job dialog](359-new-job-dialog-model-tier.md) — 0.5 days (depends on 351, 352)
- [x] [360 — Show model tier and resolved model on the Job detail page](360-job-detail-model-tier.md) — 0.5 days (depends on 351, 353)
- [x] [361 — Select a workflow's default model tier in the Workflow editor](361-workflow-editor-default-tier.md) — 0.5 days (depends on 354)
- [x] [362 — Override model tier per job card in the Workflow editor](362-workflow-card-tier-override.md) — 0.5 days (depends on 361)
- [x] [363 — Select model tier in tablet New job](363-tablet-new-job-model-tier.md) — 0.5 days (depends on 351, 352)
- [x] [364 — Select model tier when starting a workflow in tablet mode](364-tablet-workflow-start-model-tier.md) — 0.5 days (depends on 354)

## Parallelization guide

- After **349**, **350** (node settings API) and **351** (job draft/ledger) can run in parallel.
- After **350**, **358** (Settings UI) can run immediately in parallel with scheduling (**352**).
- After **351**, **356** (CLI submit & docs) can run immediately in parallel with **352**.
- After **352**, **353** (worker execution), **354** (workflow planning), **359** (New job UI), and **363** (tablet New job UI) can all run in parallel.
- After **354**, **355** (workflow persistence), **357** (Client API / CLI start), **361** (Workflow editor default tier), and **364** (tablet workflow start) can all run in parallel.

## Done when

All 16 slices ([349](349-model-tier-provider-defaults.md)–[364](364-tablet-workflow-start-model-tier.md)) are completed, the affected journeys ([J05](../journeys.md), [J07](../journeys.md), [J08](../journeys.md), [J10](../journeys.md), [J22](../journeys.md), [J24](../journeys.md), [J28](../journeys.md)) are updated, and `npm test` is green.

## Notes

Owner's original request:
> WHEN a user is creating a job or workflow THEN the user shall be able to select the tier of model. The tier of each AI provider is configurable. There are 4 tiers: 1. Frontier (Astra, Fable, Carbon) 2. Deep Work (Opus, Sol, Neon) 3. Balanced (Sonnet, Terra, Helium) 4. Fast (Haiku, Luna, Flash-Lite). Create detailed very thin sliced issues that can be implemented by .5 days by 1 intermediate developer. All issues under one epic.

Critical invariant (`AGENTS.md`): model tier selection must never weaken or alter built-in unrestricted launch flags (`--dangerously-skip-permissions` for `agy` and `claude`; `--yolo` for `codex` and `copilot`) and must never rewrite owner-configured `Tutti:Agents:<name>:Arguments` templates.

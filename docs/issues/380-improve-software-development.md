# 380 — Save Improve Software Development

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Repeat the Relay Tally experiment from a saved workflow. Compare a single computer with distinct workers, improve one bottleneck at a time and keep the evidence.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Saved templates
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Parameters
- [L2-098](../specs/L2.md#l2-098-workflow-files) — Workflow files
- [L2-259](../specs/L2.md#l2-259-workflow-run-wizard) — Guided launch

## Design

- [Workflow templates](../detailed-designs/workflows/workflow-templates/README.md)
- [Experiment procedure](../workflows/README.md#improve-software-development)

## Definition of done

- [x] 1–2. N/A. Existing template capabilities and J24 cover this configuration.
- [x] 3–5. N/A. No product UI changes.
- [x] 6. Use the existing template design and document the measurement procedure.
- [x] 7. Verify the graph, wizard, measurement logic and export without dispatching. Run `npm test`.
- [x] 8. Record verification and publish on main.

## Notes

Keep the original Software Development and Hill Climb templates intact. A launch can publish tested software. Saving and previewing must start no work.

[Improve Software Development](https://tutti.local/workflows/new?template=72095202-fe68-4b6c-8c3f-00db0599a194) was saved on the origin. The API validated the portable file and returned the same definition on download. Playwright checked all twelve questions and previewed a changed target without starting a run. Simulated workers verified timing, placement and failure handling. Live deployment and optimization were intentionally left unrun.

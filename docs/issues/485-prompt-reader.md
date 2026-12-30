# 485 — Read workflow job prompts in full screen

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

Open the selected job prompt in full screen and understand its purpose from exactly 50 plain words. Cover existing local prompts and keep reader text out of agent instructions.

## Requirements

- [L2-349](../specs/L2.md#l2-349-read-job-prompts) — Read job prompts

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=wPR84A3AcDCX9QfokxGss5) · [Inspector](../mocks/pages/workflows/running.html) · [Reader](../mocks/pages/workflows/prompt-reader.html)

- [Detailed design](../detailed-designs/workflows/prompt-reader/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Preserve saved runs, prompt content and selection when reading.

The prompt controls include “prompt” in their names to distinguish them from graph expansion and closing the job page. Explanations are automatic. A local, prompt-specific description takes precedence over browser generation and the offline reading. Local descriptions and private prompts stay out of source control.

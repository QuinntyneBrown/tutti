# 413 — Admit valid workflow file dependencies on peers

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 1 day

## Goal

Allow a free peer to claim a workflow step with published inputs and let existing ledger gaps heal automatically.

## Requirements

- [L2-046](../specs/L2.md#l2-046-peer-input-hardening) — Validate typed workflow drafts
- [L2-287](../specs/L2.md#l2-287-files-from-earlier-steps) — Preserve pinned file sources
- [L2-017](../specs/L2.md#l2-017-anti-entropy-reconciliation) — Repair old gaps

## Design

- [Detailed design](../detailed-designs/mesh/input-hardening/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A — backend only)
- [x] 4. HTML mocks match the design (N/A — backend only)
- [x] 5. Design system updated (N/A — backend only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [410](410-factory-coordination.md). Both receivers kept asking for Mac sequence 40125 even after transfer acknowledgement. A read-only replay of 33 creation records from that point failed validation on all 18 with inputsFrom, including audit 41479 and implementation 41486. A transport acknowledgement cannot resolve a permanent admission error.

Preserve strict public parsing. Test malformed dependencies, old history, snapshots, duplicate delivery and a peer taking the dependent step. Upgrade receiving nodes before declaring factory recovery. No history clearing or resubmission.

## Result

The failure was reproduced as `inputsFrom: Unknown property.` The patched validator accepted 33 of 33 original creations versus 15 of 33 before. The remote-consumer workflow executed on the second node with the expected file. The separate gap test stored exactly one copy and advanced the contiguous digest. All 61 targeted tests passed including peer limits, ledger repair, local-only isolation and job artifacts. No production events were rewritten.

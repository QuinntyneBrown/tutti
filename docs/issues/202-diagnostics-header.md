# 202 — Show one header on Troubleshoot

**Status:** Completed · **Type:** Bug · **Journey:** J17 · **Effort:** 1 day

## Goal

Open Troubleshoot from Computers, a job or a direct link with just the page header. Keep the Jobs link, factory identity, theme toggle and scrolling content.

## Requirements

- [L2-109](../specs/L2.md#l2-109-guide-owners-through-verified-repairs) — Guide owners through verified repairs

## Design

- [Factory troubleshooting](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mYZ4wPaMwAQLyUfnFhu3F5)
- [Troubleshoot mock](../mocks/pages/diagnostics/default.html)
- [Page layout](../design-system/components/page-layout.html)
- [Detailed design](../detailed-designs/observability/owner-checks/README.md)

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

On 0.1.102 both the factory and standalone headers appeared on the diagnostics route. The shell now lets the standalone page provide the only header and leaves document scrolling enabled. Browser checks for plain and job-specific URLs failed with two banners before the fix. They now find one banner, one theme control and a working Jobs link that restores the board toolbar. Checked both themes from 320 to 1728 pixels wide.

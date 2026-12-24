# 288 — Notifications disappear after 5 seconds

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 0.25 days

## Goal

Every toast in the web UI, failures such as "Job failed" included, goes away by itself 5 seconds after it appears.

## Requirements

- [L2-265](../specs/L2.md#l2-265-toast-notifications-dismiss-themselves) — Toast notifications dismiss themselves

## Design

- [Job toasts](../detailed-designs/web-ui/job-toasts/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L1-012 and new L2-265
- [x] 2. Journeys updated at start — J09
- [x] 3. Magic Patterns design confirmed (UI) — file "Tutti Peer Network Branding", design "Tutti App", [Factory screen](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) with its `toast` control set to `failed`, and the shared `Toast`. The change is timing only, so the design was not edited
- [x] 4. HTML mocks match the design (UI) — no visual change to the job-toast mocks; the mock index states the timing
- [x] 5. Design system updated (UI) — toast component, notifications pattern and accessibility rule
- [x] 6. Detailed design written — job toasts, and the toast timing in the New job dialog
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Failure toasts used to stay until dismissed; success, info and warning toasts took 6 seconds. All now take `TOAST_DURATION_MS`, 5 seconds. No caller passes its own duration.
- A toast that is both hovered and focused used to restart its timer when only one of the two left. `ToastService` now counts both.
- Banners and inline messages are not toasts and are unchanged. A failed job stays on the job board and in its detail after its toast goes.
- Accessibility: the design system used to ask for at least 8 seconds and for errors never to dismiss themselves. The owner chose 5 seconds for every toast. Error toasts such as "The job wasn't retried" are not repeated elsewhere on the page, so a reader who misses one has only the unchanged state to go by.
- Tests first failed: the three "Job failed" tests (now in `toast-lifetime.spec.ts`) still found the toast, and `toast.service.spec.ts` did not compile without the `hold` argument.
- `npm test` runs a fixed selection of 371 cases (L2-253), so the app-level tests sit outside it, like those of 283 and 284. They run with the full Angular suite (`npm --prefix frontend test`), which was run for this issue.

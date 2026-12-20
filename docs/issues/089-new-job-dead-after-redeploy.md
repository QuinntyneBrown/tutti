# 089 — New job does nothing in a tab opened before a redeploy

**Status:** Completed · **Type:** Slice · **Journey:** J02 · **Effort:** 0.25 day

## Goal

**New job** (and the job drawer and Settings) keep working in a tab that was open while Tutti was redeployed.

## Bug

On `https://tutti.local/jobs`, clicking **New job** did nothing. The dialog sits in `@defer (when newJob.opened())`, so its code is fetched on the first click. Each build renames its chunks, and a redeploy (088) removes the old ones, so a tab loaded before the redeploy asks for a chunk that no longer exists: the request is 404 and Angular logs `NG0750`. The lazy routes (`/jobs/:id`, `/settings`, `/welcome`) fail the same way. Reproduced with Playwright by answering the page's remaining chunk requests with 404 after load.

## Requirements

- [L2-037](../specs/L2.md) — New job dialog
- [L2-058](../specs/L2.md) — Local install at https://tutti.local (redeploys on completed issues)

## Fix

- The deferred New job dialog prefetches on idle, and the router preloads every lazy route, so an open tab already holds that code before any later redeploy.
- `StaleBuildReload` (an `ErrorHandler`) reloads the page once when a chunk still fails to load (`NG0750`, a failed dynamic import), so a tab caught mid-deploy picks up the new build instead of a dead button.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — N/A, a bug against existing L2-037 behaviour
- [x] 2. Journeys updated at start — N/A, J02 unchanged
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no visual change
- [x] 4. HTML mocks match the design (UI) — N/A, no visual change
- [x] 5. Design system updated (UI) — N/A, no visual change
- [x] 6. Detailed design written — N/A, the Fix section above
- [x] 7. Fixed and checked — Playwright reproduction before and after
- [x] 8. This issue's status updated; pushed to `main`

## Notes

- 2026-12-20: checked with Playwright against https://tutti.local. Before: chunks answered 404 after load, New job clicked, no dialog, `NG0750`. After: the same simulation opens the dialog, because the chunk was prefetched; a tab whose chunks were already gone reloaded once onto the live build.
- The gateway now holds page loads for up to 60 s while the node restarts (it answered `Bad Gateway` during redeploys).

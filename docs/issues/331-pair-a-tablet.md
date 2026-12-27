# 331 — Pair a tablet

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 3 days

## Goal

The owner opens tablet mode on an Android tablet or iPad on the home network, such as the one on an exercise bike. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-304](../specs/L2.md) Pair a tablet. It amends L2-076 and L2-047, which refused the app to every device except this computer, and L2-302 (Setup).

## Design

- Magic Patterns: [Settings Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5) (Tablets) and [Tablet mode · 324](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) (`pair`, `pair-wrong`)
- Mocks: `docs/mocks/pages/settings-network/tablets-*.html`, `docs/mocks/pages/tablet/pair*.html`
- [Pair a tablet](../detailed-designs/home-network/pair-a-tablet/README.md)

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

The owner accepted the proposal on 27 December 2026: pair once with a code, on the home network only, while home network access is on.

- The code works once, for 5 minutes. Settings, Network lists the paired tablets, and **Remove** ends a tablet's session at once.
- A paired tablet reaches only what tablet mode uses. It can't change network access, client tokens, sign-ins, folders or tool servers, or leave the factory.
- It can start agents that run without a sandbox, as the owner can. Anyone who holds an unlocked paired tablet can too.
- The tablet should trust Tutti's certificate first. Otherwise the browser warns, and keeping the screen on and speaking a job may not work.
- What tablet mode may call is one list, `TabletRoutes`. The browser tests of tablet mode fail when a page calls a route that is not on it.
- A tablet that isn't paired also gets the files of the app, such as its icons (L2-266 AC11). They hold nothing private.

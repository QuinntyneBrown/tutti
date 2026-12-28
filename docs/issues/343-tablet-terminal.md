# 343 — Open a terminal from any tablet page

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 1 day

## Goal

On the computer running Tutti, the owner opens Terminal (macOS) or Command Prompt (Windows) in one tap from any tablet page, with the command that starts Claude already typed. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-307](../specs/L2.md#l2-307-open-a-terminal-from-tablet-mode) — Open a terminal from tablet mode
- [L2-303](../specs/L2.md#l2-303-across-the-room) — Across the room
- [L2-304](../specs/L2.md#l2-304-pair-a-tablet) — Pair a tablet
- [L2-305](../specs/L2.md#l2-305-full-screen-throughout-tablet-mode) — Full screen throughout tablet mode

## Design

- [Magic Patterns · Tablet mode](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) has a `terminal` control for `ready`, `opening` and `failed`.
- Mocks show [Now](../mocks/pages/tablet/default.html), [opening](../mocks/pages/tablet/terminal-opening.html), [failed](../mocks/pages/tablet/terminal-failed.html), [right-handed portrait](../mocks/pages/tablet/portrait-right.html) and [Across the room](../mocks/pages/tablet/glance.html).
- [Tablet layout](../design-system/components/touch-layout.html)
- [Tablet mode](../detailed-designs/web-ui/tablet-mode/README.md)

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

The owner's words: "Given tablet mode When the user click a button that is always available THEN the web app shall launch a command prompt (windows) or terminal (MacOs). If possible, pre-populate command claude --dangerous-permissions-allowed".

- Claude Code has no option `--dangerous-permissions-allowed`. The one that does this is `--dangerously-skip-permissions`, which AGENTS.md also uses, so that is what is typed.
- A web page can't start a program, so the node does. The window opens on the computer that runs Tutti. A paired tablet has neither program and reaches only the routes of L2-304, so it has no button.
- "Pre-populate" means typed and not run. The owner presses Enter.

The [node tests](../../backend/tests/Tutti.Acceptance/OpenTerminalTests.cs) and [browser tests](../../frontend/e2e/tablet-terminal.spec.ts) first failed because the route and the button were missing. The browser tests measure the three controls on Now and Across the room at eight sizes from 320 × 640 to 1280 × 800, on both sides, at Large and Largest.

Tried on macOS with a real node: Terminal opened at the zsh prompt with the command typed and not run. In a pseudo-terminal, Enter, editing and Ctrl-C worked in zsh, and Ctrl-C in bash. **Not tried on Windows:** the tests check what the node starts and writes there with a fake process runner, and `type.ps1` was only compiled, so the window should be tried once on a Windows PC.

Three controls did not fit beside five places in portrait at the largest text, so the host's controls now have their own row in portrait at every width, not only below 576 px.

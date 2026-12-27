# 331 — Open Tutti on a tablet that is not this computer

**Status:** Open · **Type:** Slice · **Journey:** J28 · **Effort:** 3 days

## Goal

The owner opens tablet mode on an Android tablet or iPad on the home network, such as the one on an exercise bike. Part of [324](324-epic-tablet-mode.md).

## Requirements

- To be added. It changes [L2-076](../specs/L2.md), which refuses the Tutti app to every device except this computer.

## Design

- To be written.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

**Needs the owner's decision first.** Today a device on the home network can use only the client routes, with a token. The gateway answers `403` for the app itself ([115](115-home-network-access.md)). A paired tablet would get the owner's rights, so it could start agents that run without a sandbox, answer pauses and change settings.

Proposed, for the owner to accept or change:

- The owner starts pairing on this computer, which shows a code that works once, for a few minutes. The tablet enters it at `https://<name>.local:7443`.
- The tablet gets a session of its own. Settings lists paired tablets, and removing one ends its session at once.
- A paired tablet reaches only what tablet mode uses. It can't change network access, client tokens, sign-ins, folders or tool servers, or leave the factory.
- It works only on the home network, and only while home network access is on.

Until then, a touch monitor that is connected to this computer works, and so does a tablet used as a second display of it.

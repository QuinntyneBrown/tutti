# 090 — Accept jobs and Save fail in a tab opened before the node restarted

**Status:** Completed · **Type:** Slice · **Journey:** J06 · **Effort:** 0.25 day

## Goal

Changing settings (Accept jobs, Save) keeps working in a tab that was open while the node restarted, as it now does on every commit to `main` (L2-058).

## Bug

In Settings, **Accept jobs from Quinntyne** showed the consent dialog; after **I understand…** the drawer said "Accepting is still off. Tutti on this computer didn't answer." The `PUT /api/node/settings` was refused with `403 Missing or invalid CSRF token`. `LocalSession` derived CSRF tokens from a key made fresh in each node process, so every restart (each redeploy) invalidated the session cookies of every open tab, and every change from those tabs failed until a full page reload. Reproduced with Playwright: open Settings, `launchctl kickstart -k` the node, Save → 403.

## Requirements

- [L2-047](../specs/L2.md) — Local API protection (sessions and CSRF)
- [L2-049](../specs/L2.md) — Consent to accept jobs

## Fix

`LocalSession` keeps its HMAC key in the node's secret store (`ISecretStore`, name `local-session-key`; the keychain, or an owner-only file), created once. Sessions and CSRF tokens issued before a restart stay valid after it. The key never leaves the computer and is never sent to the browser; a token is still an HMAC of the session ID, so the protection of L2-047 is unchanged.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-047 text: sessions survive a restart
- [x] 2. Journeys updated at start — N/A, J06 unchanged
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no visual change
- [x] 4. HTML mocks match the design (UI) — N/A, no visual change
- [x] 5. Design system updated (UI) — N/A, no visual change
- [x] 6. Detailed design written — N/A, the Fix section above
- [x] 7. Fixed and checked — Playwright reproduction before and after
- [x] 8. This issue's status updated; pushed to `main`

## Notes

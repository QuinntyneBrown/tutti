# 091 — Stuck "already in a factory" after a restart

**Status:** Completed · **Type:** Slice · **Journey:** J01 · **Effort:** 0.5 day

## Goal

A computer that was in a factory is still in it after a restart. If it can't get its factory back, it can join again or create a factory, instead of being refused with "already in a factory".

## Bug

On the Windows install at `https://tutti.local` (088), the user joined a factory and then restarted the computer. Afterwards the Welcome page showed, but **Join** answered "This computer didn't join. This computer is already in a factory. Leave it first." and **Create** answered "This computer is already in a factory." Leave isn't offered on the Welcome page, so there was no way out.

The node log showed, at every start after the reboot:

> The factory secret factory-… is missing from the credential store or does not match. This computer stays out of factory ….

There were two causes:

1. **The secret was lost.** The node starts at boot from an S4U scheduled task (no stored password), in session 0. Credential Manager accepts a write in that logon but doesn't keep it across a restart: after the reboot `CredReadW` answered "not found", and `cmdkey /list` showed no Tutti entry.
2. **The stale membership row stayed.** `FactoryService.RestoreAsync` left `factory_membership` in place when the secret was missing. `GET /api/factory` answered `404`, because there was no current membership, so the UI showed Welcome. But create and join check the row as well, and answered `409`.

## Requirements

- [L2-004](../specs/L2.md) — Create a factory (new AC6; the Windows protected copy)
- [L2-005](../specs/L2.md) — Show and use a join code

## Design

- [Detailed design](../detailed-designs/factory/create-factory/README.md) — `FactoryService.Restore()` and the Windows store

## Fix

- `RestoreAsync` forgets the stored membership when its secret is missing or doesn't match, so create and join work again. Joining with the same factory's code brings back the same factory ID. If the credential store can't be read at all, the row stays, so a store that comes back later still restores the membership.
- On Windows the secret is also kept in `<data>/secrets/<entry>.dpapi`, encrypted with DPAPI for this computer (`WindowsProtectedFileStore`). `WindowsSecretStore` reads Credential Manager first and then that copy, so a node started at boot before anyone signs in rejoins its factory after a reboot.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-004 AC6 and the Windows protected copy
- [x] 2. Journeys updated at start — N/A, J01 unchanged (create or join still leads to Jobs)
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI change
- [x] 4. HTML mocks match the design (UI) — N/A, no UI change
- [x] 5. Design system updated (UI) — N/A, no UI change
- [x] 6. Detailed design written — create-factory README updated
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `A_node_that_lost_its_secret_can_join_again_or_create_a_factory` failed with `409`, then passed; unit tests for `WindowsSecretStore`; an integration test for the DPAPI copy
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-20: reproduced from the local install's log (`%LOCALAPPDATA%\Tutti\logs`). The node process ran in session 0 under the S4U "Tutti Node" task.
- A secret already lost before this fix can't be recovered: join again with a join code from another member (or the one you joined with).
- 2026-12-20: deployed to the Windows install. The first build still left the row: deleting the `.dpapi` copy threw `DirectoryNotFoundException` because the `secrets` folder didn't exist yet (`File.Delete` throws for a missing folder). Both file stores now skip a missing file, and restore clears the row even if deleting a secret fails. Then the node forgot the stale membership, the Welcome page's Join answered `200`, `/jobs` opened on "Quinntyne", and after a node restart the log read "Rejoined factory Quinntyne". A full reboot is still to be checked.
- 2026-12-20: on top of 090 (session key in the secret store), `npm test` failed: the hosting tests reached the real credential store, and the fake store now also held `local-session-key`, so the factory tests that counted its secrets failed. The hosting tests now register `FakeSecretStore`, factory tests look at `FakeSecretStore.FactorySecrets`, and `LocalSession` falls back to a key for this process only when the store fails, so a locked store doesn't stop the node. On Windows the session key now also lives in the DPAPI copy, so it survives a reboot under the S4U task too.

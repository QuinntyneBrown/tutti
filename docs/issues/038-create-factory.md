# 038 — Create a factory and keep its secret safe

**Status:** Completed · **Type:** Slice · **Journey:** J02 · **Effort:** 3 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

`POST /api/factory` creates a factory with a 256-bit secret held in the OS credential store, never on disk in plain form, and the node starts announcing in it.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-004](../specs/L2.md#l2-004-create-a-factory) — Create a factory (AC1-AC5)

## Design

- Detailed design to write: `docs/detailed-designs/factory/create-factory/README.md`

## Depends on

- [029 — Message envelope and AEAD encryption](029-message-envelope-and-encryption.md)
- [006 — Local durable storage and node identity](006-local-storage-and-identity.md)

## Scope

- `ISecretStore` for macOS Keychain, Windows DPAPI/Credential Manager and Linux libsecret (with an encrypted-file fallback documented).
- Factory ID from HKDF; name validation; `409` when already a member.
- Search test for the secret in raw, hex and base64 across data, logs and config.

## Out of scope

- Welcome UI (slice 040).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-004 AC1-AC5.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- `POST`/`GET /api/factory`, `FactoryService`, `FactoryRestore` (rejoins after a restart only when the stored secret derives the stored ID), table `factory_membership` (ID, name, secret entry name).
- Stores in `Adapters/SecretStores.cs`. Windows Credential Manager round-trip passed with `TUTTI_INTEGRATION=1` on Windows 11 (2026-12-19). The macOS `security` and Linux `secret-tool` stores still need a run on those systems; the Linux store falls back to `OwnerOnlyFileStore` (0600 file in a 0700 folder) and logs a warning.
- AC4 is checked over the data folder, the captured logs and the `appsettings*.json` files, in raw, hex (both cases) and base64 (standard and URL-safe) forms.

# 02 · Create a factory (J02)

> **Runtime:** 1:30 · **Audience:** Tutti users and contributors · **Journey:** J02, 100% complete

**Video:** [02-create-a-factory.mp4](02-create-a-factory.mp4) · [Film page](slides.html) · **Audio:** [MP3](02-create-a-factory.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

Creating a factory ([L2-004](../../specs/L2.md#l2-004-create-a-factory), issues
[038](../../issues/038-create-factory.md) and [040](../../issues/040-welcome-create-and-join.md)),
then finding the join code ([L2-005](../../specs/L2.md#l2-005-show-and-use-a-join-code)).

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | 3D ring with only this computer; the other places appear |
| 0:10–0:20 | welcome | Click-through: Create a factory, name "Studio", Create factory |
| 0:20–0:30 | invalid | The empty-name error: "Enter a name of 1 to 64 characters." |
| 0:30–0:42 | secret | 3D lattice for the 256-bit secret; `DeriveId` with HKDF typed in |
| 0:42–0:54 | keychain | 3D vault blocks; where the secret is and isn't stored |
| 0:54–1:06 | joincode | Settings drawer zooms to the join code; cursor on Reveal |
| 1:06–1:16 | api | `FactoryEndpoints.cs`: 400, 409 Conflict, 201 Created |
| 1:16–1:26 | close | The ring fills with computers |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/pages/welcome/default.html`, `docs/mocks/dialogs/create-factory/default.html`, `invalid.html`, `docs/mocks/dialogs/node-settings/default.html` | Screens (dark theme) |
| `backend/src/Tutti.Node/Factory/FactoryService.cs` | `DeriveId` (HKDF-SHA256, `tutti-factory-id`) |
| `backend/src/Tutti.Node/Api/FactoryEndpoints.cs` | `POST /api/factory` results |

## Notes

- The screens come from the HTML mocks, which match the Magic Patterns design. The 3D scenes are
  illustrations, not product UI.
- L2-004 says the macOS Keychain and Linux Secret Service stores aren't run on those systems yet;
  the narration names the stores, not a tested status.

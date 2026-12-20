# 05 · Configure this computer (J05)

> **Runtime:** 1:16 · **Audience:** Tutti users and contributors · **Journey:** J05, 100% complete

**Video:** [05-configure-this-computer.mp4](05-configure-this-computer.mp4) · [Film page](slides.html) · **Audio:** [MP3](05-configure-this-computer.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

The "This computer" drawer ([L2-040](../../specs/L2.md#l2-040-settings-drawer), issues
[047](../../issues/047-node-settings-and-capabilities.md) and [052](../../issues/052-node-settings-drawer.md)),
capabilities ([L2-022](../../specs/L2.md#l2-022-capability-matching)) and agent probing
([L2-028](../../specs/L2.md#l2-028-agent-profiles-and-cli-resolution)).

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | This computer as one large 3D node |
| 0:10–0:20 | name | Computer name field |
| 0:20–0:32 | accept | Accept jobs toggle; slots 1-8; 3D slot blocks |
| 0:32–0:44 | kinds | Job kinds and the `label:large-disk` label |
| 0:44–0:56 | caps | `NodeCapabilities.All` typed in; the capability list |
| 0:56–1:08 | agent | The agent card: installed, version, path, Check again |
| 1:08–1:16 | close | The ring |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/dialogs/node-settings/default.html` | The drawer (dark theme), enlarged |
| `backend/src/Tutti.Node/Settings/NodeSettings.cs` | `NodeCapabilities` |

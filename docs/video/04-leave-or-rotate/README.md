# 04 · Leave a factory or rotate its secret (J04)

> **Runtime:** 1:20 · **Audience:** Tutti users and contributors · **Journey:** J04, 100% complete

**Video:** [04-leave-or-rotate.mp4](04-leave-or-rotate.mp4) · [Film page](slides.html) · **Audio:** [MP3](04-leave-or-rotate.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

Leaving a factory ([L2-006](../../specs/L2.md#l2-006-leave-a-factory), issue
[041](../../issues/041-leave-factory.md)) and rotating its secret
([L2-007](../../specs/L2.md#l2-007-rotate-the-factory-secret), issues
[042](../../issues/042-rotate-factory-secret.md) and [067](../../issues/067-mesh-banners.md)).

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | The 3D ring |
| 0:10–0:22 | leave | The "Leave Studio?" dialog zooms in; cursor on Leave factory |
| 0:22–0:34 | goodbye | This computer drifts off the 3D ring and greys out |
| 0:34–0:46 | rotate | A new 3D key travels to every peer; the "rotated the factory secret" banner |
| 0:46–0:56 | grace | `SecretRotation.cs`: 60 s grace, new ID and key |
| 0:56–1:08 | changed | "Factory secret changed - enter a new join code to rejoin Studio." |
| 1:08–1:20 | close | The ring |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/dialogs/leave-factory/default.html`, `docs/mocks/notifications/mesh-banner/secret-rotated.html`, `secret-changed.html` | Screens (dark theme) |
| `backend/src/Tutti.Node/Factory/SecretRotation.cs` | `Grace`, `RotateAsync` |

# Welcome page

## Overview

A computer that is in no factory lands on `/welcome`, the onboarding page of the Magic Patterns (MP) Welcome screen. There the user creates a factory or joins one with a join code, then lands on the factory page. Every other route redirects here while the computer is in no factory.

- **membership** — whether this computer is in a factory, read from `GET /api/factory` (L2-004, L2-006 AC1: `404` means "in no factory")
- **local factory** — the state before the node serves `GET /api/factory` (issues 038, 039): every node answers `404`, so the app treats the computer as its own factory and keeps `/jobs` working
- **join code** — the factory name and secret in Crockford base32 groups (L2-005)

## Description

- **`FactoryStore`** (`frontend/projects/tutti/src/app/core/factory-store.ts`) — loads `GET /api/factory` once for the guards and again on the `factory` realtime scope. `membership` is `member` (200), `none` (404 once membership is served) or `local` (404 before that, or no answer). `joined(factory)` and `left()` record a create, join or leave.
- **`MEMBERSHIP_404_MEANS_NONE`** — injection token, `false` until issue 038 serves `GET /api/factory` (TODO naming issue 040). Tests set it to `true` to cover L2-035 AC1.
- **`memberGuard`, `welcomeGuard`** (`core/factory-guards.ts`) — the factory routes redirect to `/welcome` when `none`; `/welcome` redirects members to `/jobs`.
- **`WelcomePage`** (`welcome/welcome-page/`) — the library `WelcomeLayout` (mark, h1 "Pool your computers into one software factory", lead), `ChoiceCards` (Create a factory, Join with a code) and `NearbyFactories`. No API lists factories announced on the network yet, so the list shows its empty state; the listen line shows the spec's default group `239.255.77.77:47700` until presence reports the real one (issue 032).
- **`CreateFactoryDialog`** — the factory name (1-64 characters, checked before sending), `POST /api/factory { name }`. `201` records the factory, toasts "Created <name>" and opens `/jobs`. `400` shows the name error; `404` says this version can't create factories yet; `409` says the computer is already in a factory.
- **`JoinFactoryDialog`** — the join code in a mono three-row textarea, `POST /api/factory/join { joinCode }`. `200` toasts "Joined <factory name>" and opens `/jobs`; `400` (`join-code-invalid`) shows "That join code isn't valid. Check it and try again." and focuses the field; `429` asks to wait a minute; `404` says this version can't join factories yet.
- **Library additions** — `WelcomeLayout` (design system `.welcome`) and the `log-out` icon in `@tutti/components`.

Both dialogs have the default, busy (Creating… / Joining…), invalid and failed states; a failure never pretends to succeed.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-035`](../../../specs/L2.md#l2-035-factory-onboarding-page) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | When the node is not in a factory, every route redirects to `/welcome`, which offers Create a factory and Join with a code, lists the factories on the network by name and online count only, and shows what it listens on. |
| [`L2-004`](../../../specs/L2.md#l2-004-create-a-factory) | L1-002 | `POST /api/factory` creates a factory (`201`, `400` naming `name`, `409` when already a member). |
| [`L2-005`](../../../specs/L2.md#l2-005-show-and-use-a-join-code) | L1-002 | `POST /api/factory/join` joins with a code (`400 join-code-invalid`, `429` after 5 tries). |

## Diagrams

### Class structure

The page and its dialogs are composed from library components; membership lives in one store that the guards read.

![Class structure — Welcome page](diagrams/class.png)

### Join with a code

The guard sends a computer in no factory to `/welcome`; joining records the factory and lands on `/jobs`.

![Join with a code — Welcome page](diagrams/sequence-join.png)

## Open items

- `GET /api/factory`, `POST /api/factory` and `POST /api/factory/join` are not served yet (issues 038, 039). Flip `MEMBERSHIP_404_MEANS_NONE` when they are (issue 040).
- No endpoint lists the factories announced on the network (issues 032, 040); the multicast group and Wi-Fi come with presence.

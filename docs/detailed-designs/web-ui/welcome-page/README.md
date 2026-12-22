# Welcome page

## Overview

A computer that is in no factory lands on `/welcome`, the onboarding page of the Magic Patterns (MP) Welcome screen. There the user creates a factory or joins one with a join code, then lands on the factory page. Every other route redirects here while the computer is in no factory.

- **membership** — whether this computer is in a factory, read from `GET /api/factory` (L2-004, L2-006 AC1: `404` means "in no factory")
- **unavailable** — the node did not answer `GET /api/factory`, so membership is not known; the factory page shows that Tutti isn't running instead of sending the user to `/welcome`
- **join code** — the factory name and secret in Crockford base32 groups (L2-005)

## Description

- **`FactoryStore`** (`frontend/projects/tutti/src/app/core/factory-store.ts`) — loads `GET /api/factory` once for the guards and again on the `factory` realtime scope. `membership` is `member` (200), `none` (404) or `unavailable` (any other failure). `joined(factory)` and `left()` record a create, join or leave.
- **`memberGuard`, `welcomeGuard`** (`core/factory-guards.ts`) — the factory routes redirect to `/welcome` when `none`; `/welcome` redirects members to `/jobs`.
- **`WelcomePage`** (`welcome/welcome-page/`) — the library `WelcomeLayout` (mark, h1 "Pool your computers into one software factory", lead), `ChoiceCards` (Create a factory, Join with a code) and `NearbyFactories`. No API lists factories announced on the network yet, so the list shows its empty state; the listen line shows `listening on <group> · <wifi>` from `GET /api/health` (`mesh.group` and `mesh.wifi`, L2-035 AC5), falling back to `listening on 239.255.77.77:47700` without the Wi-Fi suffix when absent.
- **`CreateFactoryDialog`** — the factory name (1-64 characters, checked before sending), `POST /api/factory { name }`. `201` records the factory, toasts "Created <name>" and opens `/jobs`. `400` shows the name error; `409` says the computer is already in a factory; anything else says the secret couldn't be saved.
- **`JoinFactoryDialog`** — the join code in a mono three-row textarea, `POST /api/factory/join { joinCode }`. `200` toasts "Joined <factory name>" and opens `/jobs`; `400` (`join-code-invalid`) shows "That join code isn't valid. Check it and try again." and focuses the field; `429` asks to wait a minute; `409` says the computer is already in a factory and must leave it first.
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

- Issue 040 wired the dialogs to the endpoints served by 038 and 039 and removed the `MEMBERSHIP_404_MEANS_NONE` fallback: a `404` from `GET /api/factory` now always means "in no factory". The top bar and the Computers panel name the factory.
- **Factories on this network** (L2-035 AC4) still shows its empty state: announcements are encrypted with each factory's key, so a computer in no factory cannot read them, and no node serves a list of nearby factories yet.
- No endpoint lists the factories announced on the network (issues 032, 040); the multicast group and Wi-Fi come with presence.

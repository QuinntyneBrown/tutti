# Join a factory

## Overview

A computer joins a factory when its owner types in the join code a member shows. The code carries everything needed: the factory's name and its secret. The joining node derives the factory ID and the mesh key from the secret, stores the secret as creating a factory does, and starts announcing. Members hear it and list it as online within 5 s. A checksum catches typing mistakes. A limit on failed attempts slows anyone trying to guess codes through the local API.

- **join code**: a format version, the secret and the name, in Crockford base32 with a 4-character checksum, in hyphen-separated groups of 4. For example `0400-...-7QK2`.
- **Crockford base32**: the alphabet `0123456789ABCDEFGHJKMNPQRSTVWXYZ`. It has no `I`, `L`, `O` or `U`, so it is easy to read aloud and to type.

## Description

- **`JoinCode`** (`backend/src/Tutti.Node/Factory/JoinCode.cs`):
  - The payload is `[version = 1][secret, 32 bytes][name, UTF-8]`.
  - **Encode**: writes the payload as base32, 5 bits per character, with the last character zero-padded. It appends 4 characters for the first 20 bits of SHA-256(payload) and groups the result by 4.
  - **TryDecode**:
    1. Removes spaces and hyphens and upper-cases the text.
    2. Maps `O` to `0` and `I`/`L` to `1`.
    3. Rejects any other character outside the alphabet.
    4. Splits off the checksum and compares it, then checks that the padding bits are zero.
    5. Checks the version and that the name is valid UTF-8 of 1-64 characters.
  - Any failure makes the code invalid. Changing any one character changes the payload bits or the checksum. A random collision has a chance of 1 in 2^20. The test tries every single-character change of one code.
- **`GET /api/factory/join-code`**: answers `{ joinCode }` with `Cache-Control: no-store` (L2-005 AC1), or `404` when the node is in no factory.
- **`POST /api/factory/join`** with `{ joinCode }`:
  1. `JoinAttemptLimiter.RetryAfter()` comes first. With 5 failures in the last 60 s it answers `429` and `Retry-After`, the whole seconds until the oldest failure is 60 s old, rounded up (AC5).
  2. A body that is not valid, or a code that does not decode, counts a failure and answers `400` with problem details, `code: "join-code-invalid"` and `errors.joinCode` (AC3).
  3. A member gets `409`.
  4. Otherwise `FactoryService.JoinAsync(name, secret)` runs the same steps as creating: write the secret, insert the row, set `CurrentFactory`. The answer is `200 { factoryId, name }` (AC2). Joining needs no online peer (AC4). The node announces and waits.
- **`JoinAttemptLimiter`**: the times of recent failures, on the injected `TimeProvider`. Successful joins do not count.
- **Never logged**: neither the code nor the request body is logged. The join code holds the secret, so the whole response is `no-store`.
- **UI**: the join dialog and the "No peers found yet" message (AC4) are in [040](../../../issues/040-welcome-create-and-join.md).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-005`](../../../specs/L2.md#l2-005-show-and-use-a-join-code) | [`L1-002`](../../../specs/L1.md#l1-002-factory-creation-and-membership) | A member shows a checksummed Crockford base32 join code holding the name and secret; a node that enters it joins. Failed attempts are limited to 5 per 60 s. |

## Diagrams

### System context

The owner carries the code from one computer to the other. After that, the two nodes find each other on the network.

![System context — Join a factory](diagrams/c4-context.png)

### Components

The limiter runs first, then the decoder, then the same membership path as creating a factory.

![Components — Join a factory](diagrams/c4-component.png)

### Class structure

The join code is a pure encoding. The secret inside it derives the factory ID.

![Class structure — Join a factory](diagrams/class.png)

### Joining with a code

Only failures count towards the limit, and a valid code joins even when no member is online.

![Joining with a code — Join a factory](diagrams/sequence-join.png)

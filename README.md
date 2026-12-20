<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/tutti-logo-dark.svg">
    <img alt="Tutti" src="docs/assets/tutti-logo-light.svg" width="290">
  </picture>
</p>

<p align="center">
  <strong>A peer-to-peer software factory for autonomous coding agents.</strong>
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-blue.svg"></a>
  <img alt="Node 20+" src="https://img.shields.io/badge/node-%3E%3D20-brightgreen.svg">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-backend-512BD4.svg">
  <img alt="Angular" src="https://img.shields.io/badge/Angular-frontend-DD0031.svg">
</p>

## Overview

Tutti turns the computers on one local network into a single software factory.
Each computer runs a Tutti **node**: a .NET background service with a local API,
an encrypted peer-to-peer mesh over UDP multicast, a job worker that drives a
local agent CLI (for example `claude`), and an Angular web UI. Nodes pool their
capacity to run coding-agent jobs (specify, design, implement, test, review).
There is no central server and no shared database: the nodes together hold the
factory's state in a replicated job ledger.

## Table of contents

- [Features](#features)
- [Getting started](#getting-started)
- [Usage](#usage)
- [Repository layout](#repository-layout)
- [Documentation](#documentation)
- [Contributing](#contributing)
- [Security](#security)
- [License](#license)

## Features

- **Serverless factory** – nodes discover each other and share work over the LAN.
- **Replicated job ledger** – an append-only event log gives every node the same job state.
- **Durable jobs** – Queued → Running → Succeeded/Failed, with heartbeats, liveness and deduplication.
- **Capability matching** – jobs run on nodes that advertise the tools and agent profiles they need.
- **Live web UI** – real-time updates over Server-Sent Events.

## Getting started

### Prerequisites

- [Node.js](https://nodejs.org/) 20 or later
- [.NET SDK](https://dotnet.microsoft.com/download) (version in [`backend/global.json`](backend/global.json))
- An agent CLI such as [Claude Code](https://claude.com/claude-code)

### Install and test

```bash
git clone <repository-url> tutti
cd tutti
npm ci --prefix frontend          # Angular dependencies
npm test                          # all suites: tooling, .NET and Angular
node scripts/test.mjs dotnet      # one suite, filtered by name
```

## Usage

```bash
npm run issues      # Issues Viewer on http://127.0.0.1:4321
./scripts/deploy    # permanent macOS host at https://issues.<hostname>
```

See the [Issues Viewer design](docs/detailed-designs/developer-tooling/issues-viewer/README.md)
and [hosting on macOS](docs/hosting-macos.md).

## Repository layout

| Path | Contents |
| --- | --- |
| [`backend/`](backend/) | .NET node service and tests |
| [`frontend/`](frontend/) | Angular web UI and component library |
| [`tools/`](tools/) | Developer tooling, including the Issues Viewer |
| [`docs/specs/`](docs/specs/) | L1/L2 requirements |
| [`docs/detailed-designs/`](docs/detailed-designs/) | Detailed designs |
| [`docs/design-system/`](docs/design-system/) | Design system |
| [`docs/issues/`](docs/issues/README.md) | Numbered Markdown issues |
| [`docs/client-api/`](docs/client-api/README.md) | The client API reference and its OpenAPI document |
| [`docs/adr/`](docs/adr/) | Architecture decision records |

## Documentation

- [Requirements](docs/specs/)
- [User journeys](docs/journeys.md)
- [Detailed designs](docs/detailed-designs/)
- [Definition of done](docs/definition-of-done.md)
- [Client API](docs/client-api/README.md): send jobs to Tutti from your own programs, with [`openapi.yaml`](docs/client-api/openapi.yaml)

## Contributing

Contributions are welcome. Read the [contributing guide](CONTRIBUTING.md) and
follow the [code of conduct](CODE_OF_CONDUCT.md).

## Security

To report a vulnerability, see [SECURITY.md](SECURITY.md). Do not open a public issue.

## License

Licensed under the [MIT License](LICENSE).

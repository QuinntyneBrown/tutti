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
local agent CLI (for example `claude` or `codex`), and an Angular web UI. Nodes pool their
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
- [Claude Code](https://claude.com/claude-code) or [Codex CLI](https://developers.openai.com/codex/cli/), installed and signed in as the user running Tutti

### Install and test

```bash
git clone <repository-url> tutti
cd tutti
npm ci --prefix frontend          # Angular dependencies
npm test                          # all suites: tooling, .NET and Angular
node scripts/test.mjs dotnet      # one suite, filtered by name
```

## Usage

### Run a job with Codex

In **Settings**, use **Check again** to verify that Tutti finds `codex`. If the
node cannot find it on its PATH, set `TUTTI_AGENT_CODEX_BIN` to the executable
path in the node's environment and restart it. On Windows use a native `.exe`.
Leave the model blank to use Codex's own default or set a model and timeout
for the Codex profile.

Enter `agent:codex` under **Required capabilities** when creating a job,
or send `"requiredCapabilities": ["agent:codex"]` in the job request.
A node with only Codex can also run jobs without an agent requirement.
With both built-ins installed, Claude remains first for those jobs.

Tutti runs [Codex non-interactively](https://developers.openai.com/codex/noninteractive/)
with the `workspace-write` sandbox. The version check confirms installation.
It does not check whether the account can run a model.

### Issues Viewer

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

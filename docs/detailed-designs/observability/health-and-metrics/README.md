# Health and metrics

## Overview

Someone diagnosing a factory needs to ask each computer two things: is it all right, and what has it been doing. `/api/health` answers the first in words a person or a script can act on; `/api/metrics` answers the second as Prometheus counters, so a scraper can chart the mesh, the jobs and the claims over time.

- **component** — one part of the node with its own health: `storage`, `mesh`, `agents`
- **degraded** — the node works, but not fully: alone, isolated, or without an agent
- **series** — one Prometheus metric with its labels, e.g. `jobs{status="queued"}`

## Description

- **`HealthReport`** (`backend/src/Tutti.Node/Health/HealthReport.cs`) — builds `GET /api/health`:
  - `storage` — from `NodeHealth` (L2-018).
  - `mesh` — `status`, `mode`, joined `interfaces`, `onlinePeers`, `error`, `group` (the multicast group and port, `239.255.77.77:47700`, which the header's sync pill shows), and `wifi` (the current Wi-Fi SSID read from the OS on macOS via `ipconfig getsummary`, Linux via `iwgetid -r` / `nmcli`, or Windows via `netsh wlan show interfaces`, cached by `WifiMonitor` and refreshed on network changes, or `null` when unavailable/redacted). Degraded when the node is isolated or its configured interface is missing, or when it is in a factory with no peer online; otherwise healthy.
  - `agents` — `status` and each profile's `name`, `installed`, `version` and `reason`. With no working agent, health is unhealthy. Otherwise HealthReport ignores missing built-ins unless the owner configured a profile or an executable override. Any remaining failure degrades health. All profiles stay in the response.
  - `status` — unhealthy (and HTTP `503`) only when storage is unhealthy; otherwise the worst of storage, mesh and agents, capped at degraded, so a node without an agent is degraded, not unhealthy (L2-054 AC1).
- **`MeshMetrics`** (meter `Tutti.Mesh`) — `mesh_datagrams_sent_total` (counted as `MeshSender` seals each datagram), `mesh_datagrams_received_total` (each datagram `MeshInbox` reads, valid or not) and `mesh_rejected_total{reason}` (L2-011 reasons such as `auth-failed`, `replay`).
- **`NodeMetrics`** (meter `Tutti.Node`) — `job_duration_seconds`, a histogram of runs this node finished (from `JobStarted`, buckets 1 s to 4 h), recorded by `JobWorker` when it writes `JobCompleted`; `job_claim_conflicts_total`, which the claim protocol (050) and partition handling (065) increment.
- **`PrometheusMetrics`** — `GET /api/metrics` in the text exposition format 0.0.4 with `# HELP` and `# TYPE`: the counters above, the gauges `mesh_peers{status}` (from `PeerTable`, every status listed) and `jobs{status}` (one `GROUP BY` over the jobs table, every status listed), and the histogram's `_bucket`, `_sum` and `_count`. Both meters are standard `System.Diagnostics.Metrics`, so an OpenTelemetry exporter can be added later without changing the call sites.

### Run score

`WorkflowScores` answers `GET /api/workflows/{id}/score` and `GET /api/workflows/score?days=7|30` ([L2-269](../../../specs/L2.md#l2-269-unattended-run-score)). It stores nothing: agent time comes from the start and end events of each attempt in the ledger, and waiting time is the elapsed time that no attempt covers. A compacted job keeps only its last attempt.

`Interventions` writes one row in `workflow_interventions` per owner action, on the node that owns the run. It follows `RetryOf` back to the job the run started. A failure to write the row is logged and never undoes the owner's action. `workflow_runs.scored` is 0 for runs from before the table existed; those are shown as estimates.

`FailureCauses` holds the list of causes. `JobCompleted.Cause` carries one to every peer; for older records the cause is read from the summary Tutti wrote.

![Run score](diagrams/sequence-run-score.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-054`](../../../../docs/specs/L2.md#l2-054-health-and-metrics) | [`L1-017`](../../../../docs/specs/L1.md#l1-017-observability) | `GET /api/health` reports `storage`, `mesh` (mode, joined interfaces, online peer count and the multicast `group` as `address:port`), and `agents` (state of each profile), each as `healthy`, `degraded` or `unhealthy`. `GET /api/metrics` exposes Prometheus text including `mesh_datagrams_sent_total`, `mesh_datagrams_received_total`, `mesh_rejected_total{reason}`, `mesh_peers{status}`, `jobs{status}`, `job_duration_seconds` (histogram) and `job_claim_conflicts_total`. |
| [L2-269](../../../specs/L2.md#l2-269-unattended-run-score) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | Work finished between the owner’s interventions, per run and per period, with a cause for each job that ended without success. |

## Diagrams

### Class structure

The counters live where the events happen; the report and the renderer only read.

![Class structure — Health and metrics](diagrams/class.png)

### Scrape and check

Both endpoints compute their answer on request.

![Scrape and check — Health and metrics](diagrams/sequence-scrape.png)

# Node telecommands

The default listener is UDP `127.0.0.1:47703`. Each operator needs a key and an explicit command allowlist.

All telecommands accepted by a Tutti node over UDP. See [Observe and command](detailed-designs/telemetry/observe-and-command/README.md) for authentication, authorization and wire format details.

| Command name | Parameter | Description |
| --- | --- | --- |
| StopNode | — | Temporarily halt job admission and requeue running jobs |
| StartNode | — | Resume job admission after a temporary supervisor stop |
| ProbeAgents | — | Re-probe installed agent CLIs and refresh availability |
| UpdateSettings | settings | Partial owner node settings patch object |
| CreateFactory | name | Display name for the newly created factory |
| Connect | networkId | Target provisioned factory UUID to join |
| Disconnect | networkId | Active factory UUID to confirm leaving |
| Disconnect | mode | Running job handling mode: Requeue or Cancel |
| RotateSecret | networkId | Active factory UUID whose secret rotates |
| SubmitJob | draft | Owner job draft object without callbacks |
| PickUpJob | jobId | Queued job UUID to claim on this node |
| CancelJob | jobId | Locally submitted active job UUID to cancel |
| RetryJob | jobId | Locally submitted failed or cancelled job UUID |
| RetryCallback | jobId | Locally submitted job UUID with failed callback |

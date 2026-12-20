# 17 · Diagnose the factory

A job is taking longer than expected. Start with the node, then narrow the search to a single run.

Ask the local node for its health report. Read storage, mesh and agents separately. A successful request can still report degraded health.

A lone factory member can report a degraded mesh. If storage is unhealthy, the endpoint returns service unavailable. Investigate that first.

Compare the agent report with Settings. Here one optional provider is missing. An unused built in profile can be absent without degrading health.

For a wider view, inspect metrics. Compare job counts by status with peer counts, then look at the duration of jobs this node finished.

Open the job history for the sequence of events. Match its time and job identifier to the node’s daily logs.

The node keeps fourteen days of structured logs. Filter by job, then compare the node and peer identifiers around the time of the delay.

Check health for the cause, metrics for the scale, and history for the individual run.

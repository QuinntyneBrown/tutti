# 13 · Run a multi-stage pipeline

You want a review after tests pass. Build that order into the jobs, so nobody has to watch the clock.

Queue a specification first. Give it a distinct title so you can find it when you prepare the design job.

In the design draft, find Runs after. Search for the specification by title and select it. The earlier job must already exist.

Repeat the same step for implementation, tests and review. Each job names the one immediately before it. Priority alone cannot enforce this order.

The board shows dependent work as Blocked. When every prerequisite succeeds, that job moves to Queued and can be claimed.

If a prerequisite fails or is cancelled, its dependent job is cancelled. A retry has a new identifier. Rebuild the downstream links to point to it.

Use Runs after for ordering. Check the final review to see what the pipeline delivered.

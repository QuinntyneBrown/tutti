# 19 · Run jobs from a client program

A script needs a number it can use, even when the agent prints several lines of progress.

Send a custom job with a prompt and a ten minute limit. The timer covers agent execution, so waiting in the queue does not count.

Send an idempotency key with the request. If the reply disappears, repeat the same key and body within a day to avoid duplicate work.

Look for the client and its key on the job page. If the job stays queued, read the waiting message before submitting anything else.

Check the schema section. This existing job requested none. Our example requires an integer, so a string would fail validation.

Read the final value from the result. If validation fails, inspect the output errors. The output endpoint separately returns what the agent printed.

A client can cancel only its own jobs. For a running job, wait for the agent to stop and confirm the final status.

Save the identifier, check the final status, then pass the validated value to your script.

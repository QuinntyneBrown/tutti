# 20 · Follow a client's job live

Your client can follow every line as a job runs, or wait for one call when it ends.

Request the job’s event stream with a bearer token. For a browser event source, only this route accepts an access token in the address.

The output lines on a job page represent progress. The event stream also sends status changes. The final status carries the result.

Save the identifier of each processed event. After a drop, reconnect with the last one. If you receive reset, clear your view before replaying.

For a completion callback, include a local receiver address and a random secret in the draft. Here the original job has no callback.

Before using the payload, check the signature over the timestamp, a dot and the raw body. Reject stale deliveries and skip repeats.

Return a successful response within ten seconds. Otherwise, check the attempts on the job page. Tutti can try four more times.

Save event identifiers to resume a stream. Save delivery identifiers to recognize a repeated callback.

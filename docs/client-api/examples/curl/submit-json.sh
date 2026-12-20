#!/usr/bin/env bash
# Sends a job whose output is JSON that must match a schema, with a 10-minute time limit:
#   ./submit-json.sh total.schema.json "Count the invoices in invoices/." [idempotency key]
# Prints the job's ID. The idempotency key makes retrying safe: curl sends the request again after a network
# error, and Tutti answers a repeat with the same job instead of making a second one. Without a key, one is made.
. "$(dirname "$0")/tutti.sh"
schema="${1:?Give a JSON Schema file and the prompt: ./submit-json.sh <schema.json> \"<prompt>\" [key]}"
prompt="${2:?Give the prompt after the schema file.}"
key="${3:-$(date +%Y%m%d%H%M%S)-$$}"

jq -n --arg prompt "$prompt" --slurpfile schema "$schema" '{
    kind: "custom",
    title: ($prompt | split("\n")[0] | .[0:200]),
    prompt: $prompt,
    timeLimitSeconds: 600,
    output: { format: "json", schema: $schema[0] }
  }' |
  api "$TUTTI_URL/api/jobs" --header 'Content-Type: application/json' --header "Idempotency-Key: $key" \
    --retry 3 --retry-all-errors --data @- | jq -r .jobId
